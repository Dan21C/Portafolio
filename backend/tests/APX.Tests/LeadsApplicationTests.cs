using APX.Api;
using APX.Application.Common;
using APX.Application.Leads;
using APX.Domain.Admin;
using APX.Domain.Leads;
using APX.Domain.Requests;
using APX.Infrastructure.Leads;
using APX.Infrastructure.Persistence;
using APX.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace APX.Tests;

/// <summary>Casos de uso de leads sin base de datos.</summary>
public sealed class LeadsApplicationUnitTests
{
    [Theory]
    [InlineData("Ada", "Ada", null)]
    [InlineData("Ada Lovelace", "Ada", "Lovelace")]
    [InlineData("Ada Lovelace Byron", "Ada", "Lovelace Byron")]
    [InlineData("Ana María Pérez Gómez", "Ana María", "Pérez Gómez")]
    [InlineData("   ", null, null)]
    public void Splits_full_name_from_web_form(string name, string? first, string? last) =>
        Assert.Equal((first, last), ContactIntakeService.SplitName(name));

    [Fact]
    public void Score_weights_override_defaults_from_configuration_in_snake_or_pascal_case()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Leads:Cadence:MaxAttempts"] = "6", ["Leads:Scoring:Industry:tourism"] = "30", ["Leads:Scoring:Industry:Education"] = "1", ["Leads:Scoring:Replied"] = "40",
        }).Build();
        var options = LeadsConfiguration.Load(config);
        Assert.Equal(6, options.Cadence.MaxAttempts); Assert.Equal(14, options.Cadence.WindowDays);
        Assert.Equal(30, options.ScoreWeights.Industry[Industry.Tourism]); Assert.Equal(1, options.ScoreWeights.Industry[Industry.Education]);
        Assert.Equal(15, options.ScoreWeights.Industry[Industry.Retail]); Assert.Equal(40, options.ScoreWeights.Replied);
    }

    [Fact]
    public void Invalid_score_key_fails_at_startup()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Leads:Scoring:Industry:mining"] = "10" }).Build();
        Assert.Throws<InvalidOperationException>(() => LeadsConfiguration.Load(config));
    }
}

/// <summary>Casos de uso de leads contra un Postgres real (APX_TEST_CONNECTION_STRING): deduplicación, efectos de interacciones, idempotencia y round-robin.</summary>
public sealed partial class LeadsApplicationTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("APX_TEST_CONNECTION_STRING")!;
    private static readonly LeadOptions Options = new(new CadencePolicy(), new LeadScoreWeights());
    private static readonly SemaphoreSlim Seeded = new(1, 1);
    private static bool _seeded;
    private static readonly Guid BaseSalesUserId = Guid.Parse("7f000000-0000-0000-0000-00000000c0de");

    private static ApxDbContext Db() => new(new DbContextOptionsBuilder<ApxDbContext>().UseNpgsql(ConnectionString).Options);

    private sealed class Scope : IAsyncDisposable
    {
        public Scope() { Db = LeadsApplicationTests.Db(); Repository = new EfLeadsRepository(Db); Contacts = new ContactService(Repository, Options, TimeProvider.System); Companies = new CompanyService(Repository, TimeProvider.System); Intake = new ContactIntakeService(Repository, Contacts, Options, TimeProvider.System); }
        public ApxDbContext Db { get; }
        public EfLeadsRepository Repository { get; }
        public ContactService Contacts { get; }
        public CompanyService Companies { get; }
        public ContactIntakeService Intake { get; }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static async Task<Scope> NewScope()
    {
        await Seeded.WaitAsync();
        try
        {
            if (!_seeded)
            {
                var services = new ServiceCollection(); services.AddLogging(); services.AddDbContext<ApxDbContext>(o => o.UseNpgsql(ConnectionString));
                await using var provider = services.BuildServiceProvider();
                await provider.InitializeDatabaseAsync(includeDevelopmentData: true);
                // Comercial estable: así el round-robin nunca cae en admins temporales que otras clases de prueba borran en paralelo.
                await using var db = Db();
                if (!await db.AdminUsers.AnyAsync(x => x.Id == BaseSalesUserId))
                {
                    var role = await db.Roles.SingleAsync(x => x.Name == "Comercial");
                    var user = new AdminUser { Id = BaseSalesUserId, Email = "comercial-base@apx.test", DisplayName = "Comercial base", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
                    user.UserRoles.Add(new AdminUserRole { AdminUserId = user.Id, RoleId = role.Id }); db.AdminUsers.Add(user); await db.SaveChangesAsync();
                }
                await db.AdminUsers.Where(x => x.Id == BaseSalesUserId).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, AdminUserStatus.Active));
                _seeded = true;
            }
        }
        finally { Seeded.Release(); }
        return new Scope();
    }

    private static readonly Actor Agent = Actor.Agent("pruebas");
    private static string Unique(string prefix) => $"{prefix}{Guid.NewGuid():N}"[..(prefix.Length + 12)];
    private static ContactInput Input(string? email, string? firstName = "Ada", string? companyName = null, string? companyDomain = null, string? phone = null) =>
        new(firstName, "Lovelace", "Gerente de mercadeo", "marketing", "manager", "decision_maker", email, "valid", 95, phone, false, false, null,
            null, companyName, companyDomain, null, null, null, null, null, null, null, null, null, null, null, null, null, ["feria"], null);

    private static async Task<ContactDetailDto> Create(ContactInput input)
    {
        await using var s = await NewScope();
        var result = await s.Contacts.CreateAsync(input, Agent, default);
        Assert.True(result.Succeeded, result.Error?.Detail);
        return result.Value!;
    }

    private static async Task<InteractionResultDto> Interact(Guid contactId, string direction, string outcome, string? externalId = null, string channel = "email")
    {
        await using var s = await NewScope();
        var result = await s.Contacts.AddInteractionAsync(contactId, new(channel, direction, outcome, "Asunto", "Cuerpo", null, externalId, null, null, null), Agent, default);
        Assert.True(result.Succeeded, result.Error?.Detail);
        return result.Value!;
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Create_normalizes_assigns_defaults_and_deduplicates_company_by_domain()
    {
        var domain = $"{Unique("acme")}.co";
        var first = await Create(Input($"  ADA@{domain.ToUpperInvariant()} ", companyName: "Acme"));
        Assert.Equal($"ada@{domain}", first.Email);
        Assert.Equal(domain, first.Company!.Domain);
        Assert.Equal("new", first.LifecycleStatus);
        Assert.NotNull(first.NextStepAt);
        Assert.True(first.LeadScore > 0);
        Assert.Single(first.StatusHistory);
        Assert.Equal("Manual", first.SourceName);

        var second = await Create(Input($"bob@{domain}", "Bob", companyName: "Acme S.A.S."));
        Assert.Equal(first.Company.Id, second.Company!.Id);

        await using var s = await NewScope();
        var duplicate = await s.Contacts.CreateAsync(Input($"ada@{domain}"), Agent, default);
        Assert.Equal(ErrorType.Conflict, duplicate.Error!.Type);
        Assert.Equal("contact_email_exists", duplicate.Error.Code);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Interactions_apply_effects_and_meeting_creates_a_single_opportunity()
    {
        var contact = await Create(Input($"{Unique("c")}@ejemplo-leads.co"));
        var sent = await Interact(contact.Id, "outbound", "sent");
        Assert.Equal(1, sent.Contact.AttemptsCount);
        Assert.Equal("contacted", sent.Contact.LifecycleStatus);
        Assert.NotNull(sent.Contact.FirstContactAt);

        var reply = await Interact(contact.Id, "inbound", "replied_positive");
        Assert.Equal("replied", reply.Contact.LifecycleStatus);
        Assert.NotNull(reply.Contact.LastReplyAt);
        Assert.True(reply.Contact.LeadScore > sent.Contact.LeadScore);

        var meeting = await Interact(contact.Id, "inbound", "meeting_booked");
        Assert.NotNull(meeting.OpportunityId);
        Assert.Equal(meeting.OpportunityId, meeting.Interaction.OpportunityId);
        var again = await Interact(contact.Id, "inbound", "meeting_booked");
        Assert.Null(again.OpportunityId);
        Assert.Single(again.Contact.Opportunities);
        Assert.Equal("meeting", again.Contact.Opportunities[0].Stage);
        Assert.Equal(4, again.Contact.Interactions.Count);
        Assert.Contains(again.Contact.StatusHistory, h => h.ToStatus == "replied" && h.ChangedByAgent == "pruebas");
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Interaction_is_idempotent_by_channel_and_external_id()
    {
        var contact = await Create(Input($"{Unique("i")}@ejemplo-leads.co"));
        var externalId = Unique("msg-");
        var first = await Interact(contact.Id, "outbound", "sent", externalId);
        var second = await Interact(contact.Id, "outbound", "sent", externalId);
        Assert.True(first.Created); Assert.False(second.Created);
        Assert.Equal(first.Interaction.Id, second.Interaction.Id);
        Assert.Equal(1, second.Contact.AttemptsCount);
        // El mismo id en otro canal es otro mensaje.
        var whatsapp = await Interact(contact.Id, "outbound", "sent", externalId, "linkedin");
        Assert.True(whatsapp.Created);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Unsubscribe_blocks_contact_permanently()
    {
        var contact = await Create(Input($"{Unique("u")}@ejemplo-leads.co"));
        var result = await Interact(contact.Id, "inbound", "unsubscribe_request");
        Assert.Equal("do_not_contact", result.Contact.LifecycleStatus);
        Assert.Equal("opted_out", result.Contact.ConsentStatus);
        Assert.True(result.Contact.IsBlocked);
        Assert.Equal(0, result.Contact.LeadScore);

        await using var s = await NewScope();
        var back = await s.Contacts.ChangeStatusAsync(contact.Id, new("new", null, null, null, null, result.Contact.RowVersion), Actor.User(Guid.NewGuid()), default);
        Assert.Equal("contact_blocked", back.Error!.Code);
        var outbound = await s.Contacts.AddInteractionAsync(contact.Id, new("email", "outbound", "sent", null, null, null, null, null, null, null), Agent, default);
        Assert.Equal("contact_blocked", outbound.Error!.Code);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Bounce_invalidates_email_and_discards_contact_without_phone()
    {
        var contact = await Create(Input($"{Unique("b")}@ejemplo-leads.co"));
        var result = await Interact(contact.Id, "outbound", "bounced");
        Assert.Equal("invalid", result.Contact.EmailStatus);
        Assert.Equal("discarded", result.Contact.LifecycleStatus);
        Assert.Equal("Correo inválido", result.Contact.DiscardReason);
        Assert.Null(result.Contact.NextStepAt);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Status_change_requires_discard_reason_and_detects_concurrency()
    {
        var contact = await Create(Input($"{Unique("s")}@ejemplo-leads.co"));
        await using (var s = await NewScope())
        {
            var noReason = await s.Contacts.ChangeStatusAsync(contact.Id, new("discarded", null, null, null, null, contact.RowVersion), Agent, default);
            Assert.Equal("discard_reason_required", noReason.Error!.Code);
            var invalid = await s.Contacts.ChangeStatusAsync(contact.Id, new("customer", null, null, null, null, contact.RowVersion), Agent, default);
            Assert.Equal("invalid_transition", invalid.Error!.Code);
        }
        await using (var s = await NewScope())
        {
            var ok = await s.Contacts.ChangeStatusAsync(contact.Id, new("contacted", null, DateTimeOffset.UtcNow.AddDays(3), "Llamar", null, contact.RowVersion), Agent, default);
            Assert.True(ok.Succeeded, ok.Error?.Detail);
            Assert.Equal("Llamar", ok.Value!.NextStepNote);
        }
        await using (var s = await NewScope())
        {
            var stale = await s.Contacts.ChangeStatusAsync(contact.Id, new("discarded", "No aplica", null, null, null, contact.RowVersion), Agent, default);
            Assert.Equal(ErrorType.Concurrency, stale.Error!.Type);
        }
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Overdue_lists_active_contacts_with_past_next_step()
    {
        var contact = await Create(Input($"{Unique("o")}@ejemplo-leads.co"));
        await using (var s = await NewScope())
        {
            var tracked = await s.Db.Contacts.SingleAsync(x => x.Id == contact.Id);
            tracked.NextStepAt = DateTimeOffset.UtcNow.AddDays(-1); await s.Db.SaveChangesAsync();
        }
        await using var scope = await NewScope();
        var overdue = await scope.Contacts.OverdueAsync(contact.OwnerId, 1, 100, default);
        var item = Assert.Single(overdue.Value!.Items, x => x.Id == contact.Id);
        Assert.True(item.IsOverdue);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Intake_fills_only_empty_fields_and_never_unblocks()
    {
        var domain = $"{Unique("dedup")}.com";
        var existing = await Create(Input($"ana@{domain}", "Ana María", companyName: "Dedup"));
        await using (var s = await NewScope())
        {
            var result = await s.Intake.UpsertAsync(new("Otra", "Persona", $"ANA@{domain}", "3001234567", "Otra empresa", null, "Medellín", "Directora", "pruebas", null), LeadSourceType.Hunter, Agent, default);
            Assert.Equal(IntakeOutcome.Updated, result!.Outcome);
            Assert.Equal(existing.Id, result.ContactId);
        }
        await using (var s = await NewScope())
        {
            var contact = await s.Db.Contacts.Include(x => x.Company).SingleAsync(x => x.Id == existing.Id);
            Assert.Equal("Ana María", contact.FirstName); // no se pisa lo editado a mano
            Assert.Equal("Gerente de mercadeo", contact.JobTitle);
            Assert.Equal("+573001234567", contact.Phone); // estaba vacío: se llena
            Assert.Equal("Dedup", contact.Company!.Name);
        }
        // Nuevo correo del mismo dominio: se asocia a la empresa existente.
        await using (var s = await NewScope())
        {
            var result = await s.Intake.UpsertAsync(new("Luis", null, $"luis@{domain}", null, null, null, null, null, "pruebas", null), LeadSourceType.Hunter, Agent, default);
            Assert.Equal(IntakeOutcome.Created, result!.Outcome); Assert.False(result.CompanyCreated);
            var contact = await s.Db.Contacts.AsNoTracking().SingleAsync(x => x.Id == result.ContactId);
            Assert.Equal(existing.Company!.Id, contact.CompanyId);
        }
        // Bloqueado: vuelve a llegar y sigue bloqueado.
        await Interact(existing.Id, "inbound", "unsubscribe_request");
        await using (var s = await NewScope())
        {
            await s.Intake.UpsertAsync(new("Ana", null, $"ana@{domain}", null, null, null, null, null, "web_form:APX-X", null), LeadSourceType.WebForm, Actor.System, default);
            var contact = await s.Db.Contacts.AsNoTracking().SingleAsync(x => x.Id == existing.Id);
            Assert.Equal(LifecycleStatus.DoNotContact, contact.LifecycleStatus); Assert.Equal(ConsentStatus.OptedOut, contact.ConsentStatus);
        }
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Web_form_request_creates_contact_and_backfill_dry_run_writes_nothing()
    {
        var email = $"{Unique("form")}@gmail.com";
        var request = new ProjectRequest { Id = Guid.NewGuid(), RequestNumber = Unique("T-"), Name = "Carlos Ruiz", Company = "Eventos Ruiz", Email = email, Phone = "310 770 0619", City = "Bogotá", PrivacyAcceptedAt = DateTimeOffset.UtcNow, PrivacyPolicyVersion = "2026-08", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        await using (var s = await NewScope()) { s.Db.ProjectRequests.Add(request); await s.Db.SaveChangesAsync(); }

        await using (var s = await NewScope())
        {
            var report = await s.Intake.BackfillProjectRequestsAsync(dryRun: true, default);
            Assert.True(report.DryRun);
            Assert.Contains(report.Items, x => x.RequestNumber == request.RequestNumber && x.Action == "crearía contacto");
        }
        await using (var s = await NewScope())
        {
            Assert.Null((await s.Db.ProjectRequests.AsNoTracking().SingleAsync(x => x.Id == request.Id)).ContactId);
            Assert.False(await s.Db.Contacts.AnyAsync(x => x.Email == email));
        }

        await using (var s = await NewScope()) Assert.NotNull(await s.Intake.LinkProjectRequestAsync(request.Id, default));
        await using (var s = await NewScope())
        {
            var linked = await s.Db.ProjectRequests.AsNoTracking().SingleAsync(x => x.Id == request.Id);
            var contact = await s.Db.Contacts.AsNoTracking().Include(x => x.Source).Include(x => x.Company).SingleAsync(x => x.Id == linked.ContactId);
            Assert.Equal(("Carlos", "Ruiz"), (contact.FirstName, contact.LastName));
            Assert.Equal("+573107700619", contact.Phone);
            Assert.Equal(LeadSourceType.WebForm, contact.Source!.Type);
            Assert.Equal(ConsentStatus.OptedIn, contact.ConsentStatus);
            Assert.Equal("Eventos Ruiz", contact.Company!.Name);
            Assert.Null(contact.Company.Domain); // gmail no identifica a la empresa
            Assert.Equal($"Atender solicitud {request.RequestNumber}", contact.NextStepNote);
        }
        // Ya enlazada: un segundo intento no hace nada.
        await using (var s = await NewScope()) Assert.Null(await s.Intake.LinkProjectRequestAsync(request.Id, default));
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Owner_is_assigned_round_robin_among_active_sales_users()
    {
        Guid[] sales;
        await using (var s = await NewScope())
        {
            var role = await s.Db.Roles.SingleAsync(x => x.Name == "Comercial");
            // Deja solo dos comerciales activos para que el turno sea predecible.
            await s.Db.AdminUsers.Where(x => x.UserRoles.Any(r => r.RoleId == role.Id)).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, AdminUserStatus.Disabled));
            var users = Enumerable.Range(0, 2).Select(i => new AdminUser { Id = Guid.NewGuid(), Email = $"{Unique("sales")}@apx.test", DisplayName = $"Comercial {i}", CreatedAt = DateTimeOffset.UtcNow.AddSeconds(i), UpdatedAt = DateTimeOffset.UtcNow }).ToList();
            foreach (var user in users) { user.UserRoles.Add(new AdminUserRole { AdminUserId = user.Id, RoleId = role.Id }); s.Db.AdminUsers.Add(user); }
            await s.Db.SaveChangesAsync();
            sales = users.Select(x => x.Id).ToArray();
        }
        try
        {
            var owners = new List<Guid?>();
            for (var i = 0; i < 3; i++) owners.Add((await Create(Input($"{Unique("rr")}@ejemplo-leads.co"))).OwnerId);
            Assert.All(owners, owner => Assert.Contains(owner!.Value, sales));
            Assert.NotEqual(owners[0], owners[1]);
            Assert.Equal(owners[0], owners[2]);
        }
        finally
        {
            await using var s = await NewScope();
            await s.Db.AdminUsers.Where(x => sales.Contains(x.Id)).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, AdminUserStatus.Disabled));
            await s.Db.AdminUsers.Where(x => x.Id == BaseSalesUserId).ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, AdminUserStatus.Active));
        }
    }
}
