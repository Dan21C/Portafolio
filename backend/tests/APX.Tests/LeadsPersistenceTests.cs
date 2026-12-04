using APX.Domain.Leads;
using APX.Infrastructure.Persistence;
using APX.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace APX.Tests;

/// <summary>Contra un Postgres real (APX_TEST_CONNECTION_STRING): mapeo de enums, arreglos, jsonb, filtros e idempotencia de la semilla.</summary>
public sealed class LeadsPersistenceTests
{
    private static string ConnectionString => Environment.GetEnvironmentVariable("APX_TEST_CONNECTION_STRING")!;
    private static ApxDbContext CreateContext() => new(new DbContextOptionsBuilder<ApxDbContext>().UseNpgsql(ConnectionString).Options);

    private static async Task SeedAsync()
    {
        var services = new ServiceCollection(); services.AddLogging(); services.AddDbContext<ApxDbContext>(o => o.UseNpgsql(ConnectionString));
        await using var provider = services.BuildServiceProvider();
        await provider.InitializeDatabaseAsync(includeDevelopmentData: true);
        await provider.InitializeDatabaseAsync(includeDevelopmentData: true); // idempotente
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Seed_creates_all_roles_sources_and_development_examples_once()
    {
        await SeedAsync();
        await using var db = CreateContext();
        var roles = await db.Roles.Select(x => x.Name).ToListAsync();
        Assert.Contains("Admin", roles); Assert.Contains("Editor", roles); Assert.Contains("Viewer", roles); Assert.Contains("Comercial", roles);
        Assert.Equal(4, await db.LeadSources.CountAsync(x => new[] { "Manual", "Hunter – carga CSV", "Referido", "Formulario web" }.Contains(x.Name)));
        var anato = await db.LeadEvents.Include(x => x.Venue).SingleAsync(x => x.Id == LeadsDevelopmentSeed.EventId);
        Assert.Equal(EventStatus.Verified, anato.Status); Assert.Equal("Corferias", anato.Venue!.Name); Assert.Single(anato.Sources);
        Assert.Equal(4, await db.SequenceSteps.CountAsync(x => x.SequenceId == LeadsDevelopmentSeed.SequenceId));
        Assert.Equal(SegmentStatus.Draft, (await db.Segments.SingleAsync(x => x.Id == LeadsDevelopmentSeed.SegmentId)).Status);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Contact_round_trips_enums_arrays_and_soft_delete()
    {
        await SeedAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var now = DateTimeOffset.UtcNow;
        var company = new Company { Id = Guid.NewGuid(), Name = "Empresa", Domain = $"empresa-{suffix}.co", Industry = Industry.BankingInsurance, SizeRange = CompanySizeRange.From201To1000, Technologies = ["hubspot"], CreatedAt = now, UpdatedAt = now };
        var contact = new Contact { Id = Guid.NewGuid(), Company = company, FirstName = "Ana", Email = $"ana-{suffix}@empresa.co", EmailStatus = EmailStatus.AcceptAll, Department = Department.It, LifecycleStatus = LifecycleStatus.InSequence, Tags = ["anato"], CreatedAt = now, UpdatedAt = now };
        ContactLifecycle.ChangeStatus(contact, LifecycleStatus.Discarded, Actor.Agent("n8n"), now, "Prueba");
        await using (var db = CreateContext()) { db.Contacts.Add(contact); await db.SaveChangesAsync(); }

        await using (var db = CreateContext())
        {
            var raw = await db.Database.SqlQueryRaw<string>("SELECT size_range AS \"Value\" FROM companies WHERE id = {0}", company.Id).SingleAsync();
            Assert.Equal("201_1000", raw);
            var status = await db.Database.SqlQueryRaw<string>("SELECT email_status AS \"Value\" FROM contacts WHERE id = {0}", contact.Id).SingleAsync();
            Assert.Equal("accept_all", status);
            var loaded = await db.Contacts.Include(x => x.Company).Include(x => x.StatusHistory).SingleAsync(x => x.Id == contact.Id);
            Assert.Equal(CompanySizeRange.From201To1000, loaded.Company!.SizeRange); Assert.Equal(Department.It, loaded.Department);
            Assert.Equal(["anato"], loaded.Tags); Assert.Equal(["hubspot"], loaded.Company.Technologies);
            Assert.Equal("n8n", loaded.StatusHistory.Single().ChangedByAgent);
            loaded.DeletedAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync();
        }

        await using (var db = CreateContext())
        {
            Assert.False(await db.Contacts.AnyAsync(x => x.Id == contact.Id));
            // Borrado lógico: el email queda libre para un contacto nuevo.
            db.Contacts.Add(new Contact { Id = Guid.NewGuid(), FirstName = "Ana", Email = contact.Email, CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync();
            db.Contacts.Add(new Contact { Id = Guid.NewGuid(), FirstName = "Otra", Email = contact.Email, CreatedAt = now, UpdatedAt = now });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Interaction_external_id_is_unique_per_channel()
    {
        await SeedAsync();
        var now = DateTimeOffset.UtcNow; var externalId = $"msg-{Guid.NewGuid():N}";
        var contact = new Contact { Id = Guid.NewGuid(), FirstName = "Luis", Phone = "+573000000000", CreatedAt = now, UpdatedAt = now };
        Interaction Make(InteractionChannel channel) => new() { Id = Guid.NewGuid(), ContactId = contact.Id, Channel = channel, Direction = InteractionDirection.Outbound, Outcome = InteractionOutcome.Sent, ExternalMessageId = externalId, OccurredAt = now, CreatedByType = ActorType.Agent, CreatedByAgent = "n8n", CreatedAt = now, UpdatedAt = now };
        await using var db = CreateContext();
        db.Contacts.Add(contact); db.Interactions.AddRange(Make(InteractionChannel.Email), Make(InteractionChannel.Whatsapp));
        await db.SaveChangesAsync();
        db.Interactions.Add(Make(InteractionChannel.Email));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
