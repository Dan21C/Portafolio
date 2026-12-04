using System.Security.Claims;
using APX.Application.Leads;
using APX.Domain.Leads;
using Microsoft.AspNetCore.Mvc;

namespace APX.Api;

/// <summary>API de leads para los usuarios del CRM (sesión de admin). Lectura con leads.read, escritura con leads.write.</summary>
internal static class LeadsEndpoints
{
    public static IEndpointRouteBuilder MapLeadsApi(this IEndpointRouteBuilder endpoints)
    {
        var leads = endpoints.MapGroup("/api/v1/admin/leads").RequireAuthorization(AdminAuth.LeadsRead).WithTags("Admin Leads");

        leads.MapGet("/options", async (ILeadsRepository repository, CancellationToken ct) => Results.Ok(new LeadOptionsDto(EnumOptions(), await repository.GetSourcesAsync(ct), await repository.GetOwnersAsync(ct))));

        var contacts = leads.MapGroup("/contacts");
        contacts.MapGet("/", async ([AsParameters] ContactQuery query, ContactService service, CancellationToken ct) => (await service.ListAsync(query, ct)).ToHttp());
        contacts.MapGet("/overdue", async (bool? mine, Guid? ownerId, int? page, int? pageSize, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.OverdueAsync(mine == true ? UserId(user) : ownerId, page ?? 1, pageSize ?? 50, ct)).ToHttp());
        contacts.MapGet("/{id:guid}", async (Guid id, ContactService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp()).ProducesProblem(404);
        contacts.MapPost("/", async (ContactInput request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.CreateAsync(request, Actor(user), ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/contacts/{value.Id}", value))).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(409);
        contacts.MapPut("/{id:guid}", async (Guid id, UpdateContactDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.UpdateAsync(id, request, Actor(user), ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        contacts.MapDelete("/{id:guid}", async (Guid id, [FromQuery] string? rowVersion, ContactService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, rowVersion, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(404).ProducesProblem(409);
        contacts.MapPost("/{id:guid}/status", async (Guid id, ChangeContactStatusDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.ChangeStatusAsync(id, request, Actor(user), ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        contacts.MapPost("/{id:guid}/interactions", async (Guid id, CreateInteractionDto request, ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            (await service.AddInteractionAsync(id, request, Actor(user), ct)).ToHttp(value => value.Created ? Results.Created($"/api/v1/admin/leads/contacts/{id}", value) : Results.Ok(value)))
            .RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);

        var companies = leads.MapGroup("/companies");
        companies.MapGet("/", async ([AsParameters] CompanyQuery query, CompanyService service, CancellationToken ct) => (await service.ListAsync(query, ct)).ToHttp());
        companies.MapGet("/{id:guid}", async (Guid id, CompanyService service, CancellationToken ct) => (await service.GetAsync(id, ct)).ToHttp()).ProducesProblem(404);
        companies.MapPost("/", async (CompanyInput request, CompanyService service, CancellationToken ct) =>
            (await service.CreateAsync(request, ct)).ToHttp(value => Results.Created($"/api/v1/admin/leads/companies/{value.Id}", value))).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(409);
        companies.MapPut("/{id:guid}", async (Guid id, UpdateCompanyDto request, CompanyService service, CancellationToken ct) =>
            (await service.UpdateAsync(id, request, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(400).ProducesProblem(404).ProducesProblem(409);
        companies.MapDelete("/{id:guid}", async (Guid id, [FromQuery] string? rowVersion, CompanyService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, rowVersion, ct)).ToHttp()).RequireAuthorization(AdminAuth.LeadsWrite).ProducesProblem(404).ProducesProblem(409);
        return endpoints;
    }

    private static Guid? UserId(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    private static Actor Actor(ClaimsPrincipal user) => UserId(user) is { } id ? Domain.Leads.Actor.User(id) : throw new InvalidOperationException("Authenticated admin session without user id.");

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> EnumOptions() => new Dictionary<string, IReadOnlyList<string>>
    {
        ["lifecycleStatus"] = LeadEnum.Names<LifecycleStatus>(), ["emailStatus"] = LeadEnum.Names<EmailStatus>(), ["consentStatus"] = LeadEnum.Names<ConsentStatus>(),
        ["department"] = LeadEnum.Names<Department>(), ["seniority"] = LeadEnum.Names<Seniority>(), ["decisionRole"] = LeadEnum.Names<DecisionRole>(),
        ["industry"] = LeadEnum.Names<Industry>(), ["sizeRange"] = LeadEnum.Names<CompanySizeRange>(), ["icpFit"] = LeadEnum.Names<IcpFit>(),
        ["channel"] = LeadEnum.Names<InteractionChannel>(), ["direction"] = LeadEnum.Names<InteractionDirection>(), ["outcome"] = LeadEnum.Names<InteractionOutcome>(),
        ["opportunityStage"] = LeadEnum.Names<OpportunityStage>(), ["serviceType"] = LeadEnum.Names<ServiceType>(),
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
        return new LeadOptions(cadence, weights, section["DefaultPhoneCountryCode"] is { Length: > 0 } code ? code : "57");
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
