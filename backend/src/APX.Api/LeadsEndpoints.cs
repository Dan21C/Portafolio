using System.Security.Claims;
using System.Text.Json;
using APX.Application.Leads;
using APX.Application.Leads.Import;
using APX.Domain.Leads;
using Microsoft.AspNetCore.Mvc;

namespace APX.Api;

/// <summary>API de leads para los usuarios del CRM (sesión de admin). Lectura con leads.read, escritura con leads.write.</summary>
internal static class LeadsEndpoints
{
    public static IEndpointRouteBuilder MapLeadsApi(this IEndpointRouteBuilder endpoints)
    {
        var leads = endpoints.MapGroup("/api/v1/admin/leads").RequireAuthorization(AdminAuth.LeadsRead).WithTags("Admin Leads");

        leads.MapGet("/options", async (ILeadsRepository repository, CancellationToken ct) => Results.Ok(new LeadOptionsDto(EnumOptions(), await repository.GetSourcesAsync(ct), await repository.GetOwnersAsync(ct), await repository.GetSegmentOptionsAsync(ct), await repository.GetEventOptionsAsync(ct))));

        var contacts = leads.MapGroup("/contacts");
        contacts.MapGet("/", async ([AsParameters] ContactQuery query, ContactService service, CancellationToken ct) => (await service.ListAsync(query, ct)).ToHttp());
        contacts.MapGet("/overdue", async (bool? mine, bool? today, Guid? ownerId, int? page, int? pageSize, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.OverdueAsync(mine == true ? UserId(user) : ownerId, page ?? 1, pageSize ?? 50, ct, today == true)).ToHttp());
        contacts.MapGet("/{id:guid}", async (Guid id, ContactService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp()).ProducesProblem(404);
        contacts.MapPost("/", async (ContactInput request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.CreateAsync(request, Actor(user), ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/contacts/{value.Id}", value))).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(409);
        contacts.MapPut("/{id:guid}", async (Guid id, UpdateContactDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.UpdateAsync(id, request, Actor(user), ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        contacts.MapDelete("/{id:guid}", async (Guid id, [FromQuery] string? rowVersion, ContactService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, rowVersion, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(404).ProducesProblem(409);
        contacts.MapPost("/{id:guid}/status", async (Guid id, ChangeContactStatusDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.ChangeStatusAsync(id, request, Actor(user), ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        contacts.MapPost("/{id:guid}/owner", async (Guid id, ReassignContactDto request, ContactService service, CancellationToken ct) =>
            (await service.ReassignAsync(id, request, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        contacts.MapPost("/{id:guid}/next-step", async (Guid id, ContactNextStepDto request, ContactService service, CancellationToken ct) =>
            (await service.SetNextStepAsync(id, request, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        contacts.MapPost("/{id:guid}/interactions", async (Guid id, CreateInteractionDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.AddInteractionAsync(id, request, Actor(user), ct)).ToHttp(value => value.Created ? Results.Created($"/api/v1/admin/leads/contacts/{id}", value) : Results.Ok(value)))
            .RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        contacts.MapPost("/{id:guid}/interactions/{interactionId:guid}/reply", async (Guid id, Guid interactionId, MarkReplyDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.MarkReplyAsync(id, interactionId, request, Actor(user), ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/contacts/{id}", value)))
            .RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        // Registro masivo de un correo enviado: 200 con el resultado por contacto (creado, omitido o error).
        leads.MapPost("/interactions/bulk", async (BulkSentEmailDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.BulkRegisterEmailsAsync(request, Actor(user), ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400);

        var venues = leads.MapGroup("/venues");
        venues.MapGet("/", async ([AsParameters] VenueQuery query, LeadEventService service, CancellationToken ct) => (await service.ListVenuesAsync(query, ct)).ToHttp());
        venues.MapGet("/{id:guid}", async (Guid id, LeadEventService service, CancellationToken ct) => (await service.GetVenueAsync(id, ct)).ToHttp()).ProducesProblem(404);
        venues.MapPost("/", async (VenueInput request, LeadEventService service, CancellationToken ct) =>
            (await service.CreateVenueAsync(request, ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/venues/{value.Id}", value))).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(409);
        venues.MapPut("/{id:guid}", async (Guid id, UpdateVenueDto request, LeadEventService service, CancellationToken ct) =>
            (await service.UpdateVenueAsync(id, request, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        venues.MapDelete("/{id:guid}", async (Guid id, [FromQuery] string? rowVersion, LeadEventService service, CancellationToken ct) =>
            (await service.DeleteVenueAsync(id, rowVersion, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(404).ProducesProblem(409);

        var events = leads.MapGroup("/events");
        events.MapGet("/", async ([AsParameters] EventQuery query, LeadEventService service, CancellationToken ct) => (await service.ListEventsAsync(query, ct)).ToHttp());
        events.MapGet("/{id:guid}", async (Guid id, LeadEventService service, CancellationToken ct) => (await service.GetEventAsync(id, ct)).ToHttp()).ProducesProblem(404);
        events.MapPost("/", async (EventInput request, ClaimsPrincipal user, LeadEventService service, CancellationToken ct) =>
            (await service.CreateEventAsync(request, Actor(user), ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/events/{value.Id}", value))).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(409);
        events.MapPut("/{id:guid}", async (Guid id, UpdateEventDto request, LeadEventService service, CancellationToken ct) =>
            (await service.UpdateEventAsync(id, request, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        events.MapDelete("/{id:guid}", async (Guid id, [FromQuery] string? rowVersion, LeadEventService service, CancellationToken ct) =>
            (await service.DeleteEventAsync(id, rowVersion, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(404).ProducesProblem(409);

        var companies = leads.MapGroup("/companies");
        companies.MapGet("/", async ([AsParameters] CompanyQuery query, CompanyService service, CancellationToken ct) => (await service.ListAsync(query, ct)).ToHttp());
        companies.MapGet("/{id:guid}", async (Guid id, CompanyService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp()).ProducesProblem(404);
        companies.MapPost("/", async (CompanyInput request, CompanyService service, CancellationToken ct) =>
            (await service.CreateAsync(request, ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/companies/{value.Id}", value))).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(409);
        companies.MapPut("/{id:guid}", async (Guid id, UpdateCompanyDto request, CompanyService service, CancellationToken ct) =>
            (await service.UpdateAsync(id, request, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        companies.MapDelete("/{id:guid}", async (Guid id, [FromQuery] string? rowVersion, CompanyService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, rowVersion, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(404).ProducesProblem(409);

        // Importación de Hunter: preview y confirm reciben el mismo archivo (multipart) y, opcionalmente, el mapeo corregido
        // como JSON { "email": "Email address", ... }. No se guarda el archivo entre los dos pasos.
        var imports = leads.MapGroup("/imports");
        imports.MapGet("/", async (HunterImportService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));
        imports.MapGet("/{id:guid}", async (Guid id, HunterImportService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp()).ProducesProblem(404);
        imports.MapGet("/{id:guid}/errors.csv", async (Guid id, HunterImportService service, CancellationToken ct) =>
            (await service.ErrorsCsvAsync(id, ct)).ToHttp(csv => Results.File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8", $"importacion-{id:N}-errores.csv"))).ProducesProblem(404);
        imports.MapPost("/hunter/preview", async ([FromForm] IFormFile file, [FromForm] string? mapping, [FromForm] string? profile, HunterImportService service, HunterImportOptions options, CancellationToken ct) =>
        {
            if (await ReadUpload(file, mapping, options, ct) is not { } upload) return UploadProblem(options);
            if (upload.MappingError is not null) return MappingProblem(upload.MappingError);
            return service.Preview(file.FileName, upload.Content, upload.Mapping, profile).ToHttp();
        }).DisableAntiforgery().RequireAuthorization(AdminAuth.LeadsWrite).Accepts<IFormFile>("multipart/form-data").Produces<ImportPreviewDto>().ProducesProblem(400);
        imports.MapPost("/hunter/confirm", async ([FromForm] IFormFile file, [FromForm] string? mapping, [FromForm] Guid? sourceId, [FromForm] Guid? segmentId, [FromForm] Guid? eventId, [FromForm] string? consentStatus, [FromForm] string? profile,
            ClaimsPrincipal user, HunterImportService service, HunterImportOptions options, CancellationToken ct) =>
        {
            if (await ReadUpload(file, mapping, options, ct) is not { } upload) return UploadProblem(options);
            if (upload.MappingError is not null) return MappingProblem(upload.MappingError);
            var request = new HunterImportRequest(Path.GetFileName(file.FileName), upload.Content, upload.Mapping, sourceId, segmentId, eventId, consentStatus, profile);
            return (await service.ConfirmAsync(request, Actor(user), ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/imports/{value.Id}", value));
        }).DisableAntiforgery().RequireAuthorization(AdminAuth.LeadsWrite).Accepts<IFormFile>("multipart/form-data").Produces<ImportBatchDto>(201).ProducesProblem(400);
        return endpoints;
    }

    private sealed record Upload(byte[] Content, IReadOnlyDictionary<string, string?>? Mapping, string? MappingError);

    /// <summary>Lee el archivo sin pasar del máximo configurado. Devuelve null si falta o es demasiado grande.</summary>
    private static async Task<Upload?> ReadUpload(IFormFile? file, string? mapping, HunterImportOptions options, CancellationToken ct)
    {
        if (file is null || file.Length == 0 || file.Length > options.MaxFileBytes) return null;
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        if (string.IsNullOrWhiteSpace(mapping)) return new(buffer.ToArray(), null, null);
        try { return new(buffer.ToArray(), JsonSerializer.Deserialize<Dictionary<string, string?>>(mapping), null); }
        catch (JsonException) { return new(buffer.ToArray(), null, "El mapeo debe ser un objeto JSON: { \"email\": \"Email address\", ... }."); }
    }

    private static IResult UploadProblem(HunterImportOptions options) => Results.ValidationProblem(
        new Dictionary<string, string[]> { ["file"] = [$"Sube un archivo CSV de máximo {options.MaxFileBytes / 1024 / 1024} MB."] }, title: "Archivo no válido.");
    private static IResult MappingProblem(string message) => Results.ValidationProblem(new Dictionary<string, string[]> { ["mapping"] = [message] }, title: "El mapeo de columnas no es válido.");

    private static Guid? UserId(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    private static Actor Actor(ClaimsPrincipal user) => UserId(user) is { } id ? Domain.Leads.Actor.User(id) : throw new InvalidOperationException("Authenticated admin session without user id.");

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> EnumOptions() => new Dictionary<string, IReadOnlyList<string>>
    {
        ["lifecycleStatus"] = LeadEnum.Names<LifecycleStatus>(), ["emailStatus"] = LeadEnum.Names<EmailStatus>(), ["consentStatus"] = LeadEnum.Names<ConsentStatus>(),
        ["department"] = LeadEnum.Names<Department>(), ["seniority"] = LeadEnum.Names<Seniority>(), ["decisionRole"] = LeadEnum.Names<DecisionRole>(),
        ["industry"] = LeadEnum.Names<Industry>(), ["sizeRange"] = LeadEnum.Names<CompanySizeRange>(), ["icpFit"] = LeadEnum.Names<IcpFit>(),
        ["channel"] = LeadEnum.Names<InteractionChannel>(), ["direction"] = LeadEnum.Names<InteractionDirection>(), ["outcome"] = LeadEnum.Names<InteractionOutcome>(),
        ["opportunityStage"] = LeadEnum.Names<OpportunityStage>(), ["serviceType"] = LeadEnum.Names<ServiceType>(),
        ["eventStatus"] = LeadEnum.Names<EventStatus>(), ["eventImpact"] = LeadEnum.Names<EventImpact>(),
        ["importProfile"] = LeadEnum.Names<ImportProfile>(), ["importField"] = LeadEnum.Names<ImportField>(),
    };
}

/// <summary>Opciones del módulo desde configuración (sección "Leads"). Los pesos del score se combinan con los valores por defecto.</summary>
public static class LeadsConfiguration
{
    public static LeadOptions Load(IConfiguration configuration)
    {
        var section = configuration.GetSection("Leads");
        var cadence = new CadencePolicy(section.GetValue("Cadence:MaxAttempts", 5), section.GetValue("Cadence:WindowDays", 14));
        if (cadence.MaxAttempts < 1 || cadence.WindowDays < 1) throw new InvalidOperationException("Leads:Cadence must have MaxAttempts and WindowDays greater than zero.");
        var scoring = section.GetSection("Scoring"); var d = new LeadScoreWeights();
        var weights = new LeadScoreWeights
        {
            Industry = Table(scoring.GetSection("Industry"), d.Industry), SizeRange = Table(scoring.GetSection("SizeRange"), d.SizeRange), IcpFit = Table(scoring.GetSection("IcpFit"), d.IcpFit),
            Seniority = Table(scoring.GetSection("Seniority"), d.Seniority), DecisionRole = Table(scoring.GetSection("DecisionRole"), d.DecisionRole), Department = Table(scoring.GetSection("Department"), d.Department),
            ValidEmail = scoring.GetValue("ValidEmail", d.ValidEmail), Replied = scoring.GetValue("Replied", d.Replied), RepliedPositive = scoring.GetValue("RepliedPositive", d.RepliedPositive), MeetingBooked = scoring.GetValue("MeetingBooked", d.MeetingBooked),
        };
        var options = new LeadOptions(cadence, weights, section["DefaultPhoneCountryCode"] is { Length: > 0 } code ? code : "57");
        if (section["DefaultSender"] is { Length: > 0 } sender)
            options = options with { DefaultSender = Domain.Leads.Normalize.Email(sender) ?? throw new InvalidOperationException("Leads:DefaultSender must be a valid email address.") };
        return options;
    }

    /// <summary>Sección Leads:HunterImport. Cada campo de Columns reemplaza los alias por defecto de ese campo; lo mismo IndustryKeywords.</summary>
    public static HunterImportOptions LoadHunterImport(IConfiguration configuration)
    {
        var section = configuration.GetSection("Leads:HunterImport");
        var columns = HunterImportOptions.DefaultColumns.ToDictionary(x => x.Key, x => x.Value);
        foreach (var child in section.GetSection("Columns").GetChildren())
        {
            if (!LeadEnum.TryParse<ImportField>(child.Key, out var field) && !Enum.TryParse(child.Key, true, out field)) throw new InvalidOperationException($"Leads:HunterImport:Columns: '{child.Key}' is not a valid import field ({string.Join(", ", LeadEnum.Names<ImportField>())}).");
            columns[field] = child.Get<string[]>() ?? [];
        }
        var industries = HunterImportOptions.DefaultIndustryKeywords.ToDictionary(x => x.Key, x => x.Value);
        foreach (var child in section.GetSection("IndustryKeywords").GetChildren())
        {
            if (!LeadEnum.TryParse<Industry>(child.Key, out var industry) && !Enum.TryParse(child.Key, true, out industry)) throw new InvalidOperationException($"Leads:HunterImport:IndustryKeywords: '{child.Key}' is not a valid industry.");
            industries[industry] = (child.Get<string[]>() ?? []).Select(x => x.ToLowerInvariant()).ToArray();
        }
        var sheet = HunterImportOptions.DefaultApxSheetColumns.ToDictionary(x => x.Key, x => x.Value);
        foreach (var child in section.GetSection("ApxSheetColumns").GetChildren())
        {
            if (!LeadEnum.TryParse<ImportField>(child.Key, out var field) && !Enum.TryParse(child.Key, true, out field)) throw new InvalidOperationException($"Leads:HunterImport:ApxSheetColumns: '{child.Key}' is not a valid import field.");
            sheet[field] = child.Get<string[]>() ?? [];
        }
        var d = HunterImportOptions.Default;
        var options = new HunterImportOptions(columns, industries, section.GetValue("MaxFileBytes", d.MaxFileBytes), section.GetValue("MaxRows", d.MaxRows), section.GetValue("BatchSize", d.BatchSize), section.GetValue("PreviewRows", d.PreviewRows)) { ApxSheetAliases = sheet };
        if (options.MaxFileBytes < 1 || options.MaxRows < 1 || options.BatchSize < 1 || options.PreviewRows < 1) throw new InvalidOperationException("Leads:HunterImport limits must be greater than zero.");
        return options;
    }

    private static Dictionary<T, int> Table<T>(IConfigurationSection section, Dictionary<T, int> defaults) where T : struct, Enum
    {
        var table = new Dictionary<T, int>(defaults);
        foreach (var child in section.GetChildren())
        {
            if (!LeadEnum.TryParse<T>(child.Key, out var key) && !Enum.TryParse(child.Key, true, out key)) throw new InvalidOperationException($"Leads:Scoring: '{child.Key}' is not a valid {typeof(T).Name}.");
            if (!int.TryParse(child.Value, out var points)) throw new InvalidOperationException($"Leads:Scoring:{section.Key}:{child.Key} must be an integer.");
            table[key] = points;
        }
        return table;
    }
}
