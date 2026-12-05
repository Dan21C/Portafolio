using APX.Domain.Leads;
using Microsoft.EntityFrameworkCore;

namespace APX.Infrastructure.Persistence.Seed;

/// <summary>Datos de ejemplo del módulo de leads. Solo se cargan en Development y solo si no existen.</summary>
public static class LeadsDevelopmentSeed
{
    public static readonly Guid SequenceId = Guid.Parse("72000000-0000-4000-8000-000000000001");
    public static readonly Guid VenueId = Guid.Parse("72000000-0000-4000-8000-000000000002");
    public static readonly Guid EventId = Guid.Parse("72000000-0000-4000-8000-000000000003");
    public static readonly Guid SegmentId = Guid.Parse("72000000-0000-4000-8000-000000000004");

    public static async Task SeedAsync(ApxDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (!await db.Sequences.IgnoreQueryFilters().AnyAsync(x => x.Id == SequenceId, cancellationToken))
        {
            var sequence = new Sequence { Id = SequenceId, Name = "Ferias – primer acercamiento", IsActive = true, CreatedAt = now, UpdatedAt = now };
            (int Day, string Subject)[] steps = [(1, "Idea para su stand en {{evento}}"), (3, "¿Vio la propuesta para {{empresa}}?"), (7, "Caso: cómo atraer visitantes al stand"), (14, "Último mensaje sobre {{evento}}")];
            for (var i = 0; i < steps.Length; i++)
                sequence.Steps.Add(new SequenceStep { Id = Guid.NewGuid(), StepOrder = i + 1, DayOffset = steps[i].Day, Channel = InteractionChannel.Email, TemplateSubject = steps[i].Subject, TemplateBody = "Hola {{nombre}}, …", CreatedAt = now, UpdatedAt = now });
            db.Sequences.Add(sequence);
        }
        if (!await db.Venues.AnyAsync(x => x.Id == VenueId, cancellationToken))
            db.Venues.Add(new Venue { Id = VenueId, Name = "Corferias", NormalizedName = Normalize.Name("Corferias"), City = "Bogotá", Country = "CO", Website = "https://corferias.com", CreatedAt = now, UpdatedAt = now });
        if (!await db.LeadEvents.IgnoreQueryFilters().AnyAsync(x => x.Id == EventId, cancellationToken))
            db.LeadEvents.Add(new LeadEvent
            {
                Id = EventId, Name = "Vitrina Turística ANATO", NormalizedName = Normalize.Name("Vitrina Turística ANATO"), Edition = 2027, Organizer = "ANATO",
                Category = EventCategory.TradeFair, Country = "CO", City = "Bogotá", VenueId = VenueId, Format = EventFormat.InPerson,
                StartDate = new DateOnly(2027, 2, 24), AudienceType = AudienceType.B2b, Sectors = ["tourism"], RelevanceScore = 5,
                RelevanceReason = "Expositores de turismo con presupuesto de stand: encaja con experiencias interactivas.",
                Sources = ["https://vitrinaturistica.anato.org"], Confidence = Confidence.Medium, Status = EventStatus.Prospect, Impact = EventImpact.High, LastVerifiedAt = now,
                CreatedAt = now, UpdatedAt = now,
            });
        if (!await db.Segments.IgnoreQueryFilters().AnyAsync(x => x.Id == SegmentId, cancellationToken))
            db.Segments.Add(new Segment
            {
                Id = SegmentId, Name = "Expositores turismo – ANATO 2027", EventId = EventId, Status = SegmentStatus.Draft, SequenceId = SequenceId, LeadCap = 100, Priority = 1,
                Filters = """{"version":1,"industries":["Travel & Tourism"],"countries":["CO"],"cities":[],"size_ranges":["51_200","201_1000","1000_plus"],"departments":["marketing","communications","executive"],"seniorities":["executive","director","manager"],"keywords":[],"seed_domains":[],"exclude_domains":[]}""",
                MessageAngle = "Destacar el stand en ANATO con una experiencia interactiva que capture datos de visitantes.",
                CreatedAt = now, UpdatedAt = now,
            });
        await db.SaveChangesAsync(cancellationToken);
    }
}
