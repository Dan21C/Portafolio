using System.Reflection;
using APX.Application.Leads;
using APX.Domain.Leads;
using APX.Infrastructure.Leads;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace APX.Tests;

/// <summary>Reglas de la fase 5 que no necesitan base de datos.</summary>
public sealed class LeadsPhase5UnitTests
{
    [Theory]
    [InlineData("2027-02-24", "2027-02-26", true)]
    [InlineData("2027-02-24", "2027-02-24", true)]
    [InlineData("2027-02-24", "2027-02-23", false)]
    [InlineData(null, "2027-02-23", true)]
    [InlineData("2027-02-24", null, true)]
    public void Event_end_date_cannot_be_before_start(string? start, string? end, bool valid) =>
        Assert.Equal(valid, EventRules.DatesAreValid(start is null ? null : DateOnly.Parse(start), end is null ? null : DateOnly.Parse(end)));

    [Theory]
    [InlineData(1, true)]
    [InlineData(71.9, true)]
    [InlineData(72, false)]
    [InlineData(100, false)]
    [InlineData(-10, true)] // un envío registrado con fecha anterior también cuenta
    public void Same_campaign_within_72_hours_is_duplicate(double hoursLater, bool duplicate)
    {
        var first = new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
        Assert.Equal(duplicate, EmailLogRules.IsDuplicate(first, first.AddHours(hoursLater)));
    }

    [Fact]
    public void Outbound_email_moves_new_to_contacted_with_reason_and_never_back()
    {
        var now = DateTimeOffset.UtcNow;
        var actor = Actor.User(Guid.NewGuid());
        var contact = new Contact { Id = Guid.NewGuid(), Email = "a@b.co", LifecycleStatus = LifecycleStatus.New };
        ContactRules.ApplyInteraction(contact, Email(contact, "ANATO enero", now), actor, now);
        Assert.Equal(LifecycleStatus.Contacted, contact.LifecycleStatus);
        var history = Assert.Single(contact.StatusHistory);
        Assert.Equal((LifecycleStatus.New, LifecycleStatus.Contacted, "Correo enviado (ANATO enero)", actor.UserId), (history.FromStatus!.Value, history.ToStatus, history.Reason, history.ChangedByUserId));

        foreach (var advanced in new[] { LifecycleStatus.Replied, LifecycleStatus.Qualified, LifecycleStatus.Opportunity, LifecycleStatus.Customer })
        {
            var later = new Contact { Id = Guid.NewGuid(), Email = "c@d.co", LifecycleStatus = advanced };
            ContactRules.ApplyInteraction(later, Email(later, "ANATO", now), actor, now);
            Assert.Equal(advanced, later.LifecycleStatus);
            Assert.Empty(later.StatusHistory);
        }
    }

    private static Interaction Email(Contact contact, string campaign, DateTimeOffset at) => new()
    {
        Id = Guid.NewGuid(), ContactId = contact.Id, Channel = InteractionChannel.Email, Direction = InteractionDirection.Outbound, Outcome = InteractionOutcome.Sent, Campaign = campaign, OccurredAt = at,
    };
}

/// <summary>Sedes, eventos y registro de correos contra Postgres.</summary>
public sealed partial class LeadsApplicationTests
{
    private static LeadEventService Events(Scope s) => new(new EfLeadEventsRepository(s.Db), TimeProvider.System);
    private static readonly Actor Seller = Actor.User(BaseSalesUserId);
    private static EventInput EventIn(string name, int? edition = 2027, Guid? venueId = null, string? city = "Bogotá", string? start = "2027-02-24", string? end = "2027-02-26") =>
        new(name, edition, venueId, city, "CO", start is null ? null : DateOnly.Parse(start), end is null ? null : DateOnly.Parse(end), ["tourism"], 1000, "high", "anato.org", null, null);
    private static SentEmailInput Mail(string? campaign, DateTimeOffset? sentAt = null, bool allowDuplicate = false) => new("Propuesta de stand", campaign, null, sentAt, null, null, allowDuplicate);

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Events_validate_dates_reject_duplicates_and_block_delete_when_used()
    {
        var name = Unique("Feria ");
        await using var s = await NewScope();
        var service = Events(s);

        var badDates = await service.CreateEventAsync(EventIn(name, start: "2027-03-02", end: "2027-03-01"), Seller, default);
        Assert.Contains("endDate", badDates.Error!.Errors!.Keys);

        var created = await service.CreateEventAsync(EventIn(name), Seller, default);
        Assert.True(created.Succeeded, created.Error?.Detail);
        Assert.Equal(("prospect", "high", "https://anato.org"), (created.Value!.Status, created.Value.Impact, created.Value.Website));

        // Mismo nombre (con otra capitalización y tildes) y misma edición, aunque sea en otra ciudad: duplicado.
        await using var s2 = await NewScope();
        var duplicate = await Events(s2).CreateEventAsync(EventIn(name.ToUpperInvariant(), city: "Medellín"), Seller, default);
        Assert.Equal("event_exists", duplicate.Error!.Code);
        await using var s3 = await NewScope();
        Assert.True((await Events(s3).CreateEventAsync(EventIn(name, edition: 2028), Seller, default)).Succeeded); // otra edición sí

        // Con un contacto asociado no se puede borrar.
        var input = Input($"{Unique("ev")}@ev.test") with { EventId = created.Value.Id };
        var contact = await Create(input);
        await using var s4 = await NewScope();
        var blocked = await Events(s4).DeleteEventAsync(created.Value.Id, null, default);
        Assert.Equal("event_in_use", blocked.Error!.Code);
        Assert.Contains("1 contacto", blocked.Error.Detail);

        // Resumen: 1 contacto, 1 contactado tras registrar un correo, 1 respondió tras marcar respuesta.
        await using var s5 = await NewScope();
        var sent = await s5.Contacts.AddInteractionAsync(contact.Id, new("email", "outbound", "sent", "Hola", null, null, null, null, null, null, Unique("camp")), Seller, default);
        Assert.True(sent.Succeeded, sent.Error?.Detail);
        Assert.Equal(created.Value.Id, sent.Value!.Interaction.EventId); // toma el evento del contacto
        await using var s6 = await NewScope();
        Assert.True((await s6.Contacts.MarkReplyAsync(contact.Id, sent.Value.Interaction.Id, new("replied_positive", null, "Me interesa", null, null), Seller, default)).Succeeded);
        await using var s7 = await NewScope();
        var detail = await Events(s7).GetEventAsync(created.Value.Id, default);
        Assert.Equal(new EventSummaryDto(1, 1, 1, 0), detail.Value!.Summary);

        // Sin uso sí se borra (borrado lógico) y deja de aparecer.
        await using var s8 = await NewScope();
        var other = await Events(s8).CreateEventAsync(EventIn(Unique("Congreso ")), Seller, default);
        await using var s9 = await NewScope();
        Assert.True((await Events(s9).DeleteEventAsync(other.Value!.Id, other.Value.RowVersion, default)).Succeeded);
        await using var s10 = await NewScope();
        Assert.Equal("event_not_found", (await Events(s10).GetEventAsync(other.Value.Id, default)).Error!.Code);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Event_list_filters_by_status_city_and_overlapping_dates()
    {
        var tag = Unique("Rango ");
        await using (var s = await NewScope())
        {
            var service = Events(s);
            Assert.True((await service.CreateEventAsync(EventIn(tag + " A", start: "2031-01-10", end: "2031-01-12"), Seller, default)).Succeeded);
            Assert.True((await service.CreateEventAsync(EventIn(tag + " B", city: "Cali", start: "2031-03-01", end: "2031-03-05") with { Status = "in_campaign" }, Seller, default)).Succeeded);
        }
        await using var s2 = await NewScope();
        var events = Events(s2);
        var jan = await events.ListEventsAsync(new EventQuery(tag, null, null, DateOnly.Parse("2031-01-12"), DateOnly.Parse("2031-02-01")), default);
        Assert.Equal([tag + " A"], jan.Value!.Items.Select(x => x.Name));
        var cali = await events.ListEventsAsync(new EventQuery(tag, "in_campaign", "cali", null, null), default);
        Assert.Equal([tag + " B"], cali.Value!.Items.Select(x => x.Name));
        Assert.Contains("to", (await events.ListEventsAsync(new EventQuery(null, null, null, DateOnly.Parse("2031-02-01"), DateOnly.Parse("2031-01-01")), default)).Error!.Errors!.Keys);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Venue_crud_and_delete_blocked_while_an_event_uses_it()
    {
        var name = Unique("Recinto ");
        await using var s = await NewScope();
        var venue = await Events(s).CreateVenueAsync(new(name, "Bogotá", "CO", "Cra 37 # 24", 5000, "recinto.co", null), default);
        Assert.True(venue.Succeeded, venue.Error?.Detail);
        await using var s2 = await NewScope();
        Assert.Equal("venue_exists", (await Events(s2).CreateVenueAsync(new(name.ToLowerInvariant(), "bogotá", null, null, null, null, null), default)).Error!.Code);
        await using var s3 = await NewScope();
        Assert.Contains("capacity", (await Events(s3).CreateVenueAsync(new(Unique("X "), null, null, null, 0, null, null), default)).Error!.Errors!.Keys);

        await using var s4 = await NewScope();
        var leadEvent = await Events(s4).CreateEventAsync(EventIn(Unique("Expo "), venueId: venue.Value!.Id, city: null), Seller, default);
        Assert.Equal(("Bogotá", name), (leadEvent.Value!.City, leadEvent.Value.VenueName)); // la ciudad sale de la sede

        await using var s5 = await NewScope();
        var search = await Events(s5).ListVenuesAsync(new VenueQuery(name), default);
        Assert.Equal(1, Assert.Single(search.Value!.Items).EventCount);
        await using var s6 = await NewScope();
        Assert.Equal("venue_in_use", (await Events(s6).DeleteVenueAsync(venue.Value.Id, null, default)).Error!.Code);

        await using var s7 = await NewScope();
        var moved = await Events(s7).UpdateEventAsync(leadEvent.Value.Id, new(EventIn(leadEvent.Value.Name, city: "Bogotá"), leadEvent.Value.RowVersion), default);
        Assert.True(moved.Succeeded, moved.Error?.Detail);
        await using var s8 = await NewScope();
        var stale = await Events(s8).UpdateVenueAsync(venue.Value.Id, new(new(name, "Bogotá", "CO", null, null, null, "nota"), "1"), default);
        Assert.Equal("concurrency_conflict", stale.Error!.Code);
        await using var s9 = await NewScope();
        Assert.True((await Events(s9).DeleteVenueAsync(venue.Value.Id, venue.Value.RowVersion, default)).Succeeded);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Sent_email_marks_contacted_and_rejects_same_campaign_within_72_hours()
    {
        var contact = await Create(Input($"{Unique("mail")}@mail.test"));
        var campaign = Unique("ANATO enero ");
        var sentAt = DateTimeOffset.UtcNow.AddDays(-5);
        CreateInteractionDto Sent(DateTimeOffset at, bool allow = false) => new("email", "outbound", "sent", "Propuesta", null, at, null, null, null, null, campaign, null, null, allow);

        await using var s = await NewScope();
        var first = await s.Contacts.AddInteractionAsync(contact.Id, Sent(sentAt), Seller, default);
        Assert.True(first.Succeeded, first.Error?.Detail);
        Assert.Equal(("contacted", "contacto@apxtech.com.co", campaign), (first.Value!.Contact.LifecycleStatus, first.Value.Interaction.Sender, first.Value.Interaction.Campaign));
        var history = first.Value.Contact.StatusHistory.First();
        Assert.Equal(("new", "contacted", BaseSalesUserId), (history.FromStatus, history.ToStatus, history.ChangedByUserId));
        Assert.Contains(campaign, history.Reason);

        await using var s2 = await NewScope();
        var again = await s2.Contacts.AddInteractionAsync(contact.Id, Sent(sentAt.AddHours(48)), Seller, default);
        Assert.Equal("duplicate_campaign_email", again.Error!.Code);
        await using var s3 = await NewScope();
        Assert.True((await s3.Contacts.AddInteractionAsync(contact.Id, Sent(sentAt.AddHours(80)), Seller, default)).Succeeded); // fuera de la ventana
        await using var s4 = await NewScope();
        Assert.True((await s4.Contacts.AddInteractionAsync(contact.Id, Sent(sentAt.AddHours(81), allow: true), Seller, default)).Succeeded); // confirmado a pesar del aviso
        await using var s5 = await NewScope();
        var otherCampaign = await s5.Contacts.AddInteractionAsync(contact.Id, Sent(sentAt.AddHours(81)) with { Campaign = campaign + " B" }, Seller, default);
        Assert.True(otherCampaign.Succeeded);
        Assert.Equal(1, otherCampaign.Value!.Contact.StatusHistory.Count(x => x.ToStatus == "contacted")); // no se repite el cambio de estado
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Mark_reply_links_inbound_email_and_moves_to_replied_once()
    {
        var contact = await Create(Input($"{Unique("re")}@re.test"));
        await using var s = await NewScope();
        var sent = await s.Contacts.AddInteractionAsync(contact.Id, new("email", "outbound", "sent", "Propuesta ANATO", null, DateTimeOffset.UtcNow.AddHours(-3), null, null, null, null, Unique("c")), Seller, default);
        await using var s2 = await NewScope();
        var reply = await s2.Contacts.MarkReplyAsync(contact.Id, sent.Value!.Interaction.Id, new("replied_neutral", null, "Envíenme más info", DateTimeOffset.UtcNow.AddDays(2), "Enviar portafolio"), Seller, default);
        Assert.True(reply.Succeeded, reply.Error?.Detail);
        Assert.Equal(("inbound", "Re: Propuesta ANATO", sent.Value.Interaction.Id, sent.Value.Interaction.Campaign), (reply.Value!.Interaction.Direction, reply.Value.Interaction.Subject, reply.Value.Interaction.InReplyToId, reply.Value.Interaction.Campaign));
        Assert.Equal(("replied", "Enviar portafolio"), (reply.Value.Contact.LifecycleStatus, reply.Value.Contact.NextStepNote));

        await using var s3 = await NewScope();
        Assert.Equal("reply_exists", (await s3.Contacts.MarkReplyAsync(contact.Id, sent.Value.Interaction.Id, new("replied_positive", null, null, null, null), Seller, default)).Error!.Code);
        await using var s4 = await NewScope();
        Assert.Equal("not_an_outbound_email", (await s4.Contacts.MarkReplyAsync(contact.Id, reply.Value.Interaction.Id, new("replied_positive", null, null, null, null), Seller, default)).Error!.Code);
        await using var s5 = await NewScope();
        Assert.Contains("outcome", (await s5.Contacts.MarkReplyAsync(contact.Id, sent.Value.Interaction.Id, new("sent", null, null, null, null), Seller, default)).Error!.Errors!.Keys);
        await using var s6 = await NewScope();
        Assert.Equal("interaction_not_found", (await s6.Contacts.MarkReplyAsync(Guid.NewGuid(), sent.Value.Interaction.Id, new("replied_positive", null, null, null, null), Seller, default)).Error!.Code);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Bulk_email_reports_created_skipped_and_errors_per_contact()
    {
        var campaign = Unique("Masivo ");
        var fresh = await Create(Input($"{Unique("b1")}@bulk.test"));
        var replied = await Create(Input($"{Unique("b2")}@bulk.test"));
        var already = await Create(Input($"{Unique("b3")}@bulk.test"));
        var blocked = await Create(Input($"{Unique("b4")}@bulk.test") with { ConsentStatus = "opted_out" });
        var missing = Guid.NewGuid();
        await using (var s = await NewScope())
            Assert.True((await s.Contacts.ChangeStatusAsync(replied.Id, new("replied", null, null, null, null, replied.RowVersion), Seller, default)).Succeeded);
        await using (var s = await NewScope())
            Assert.True((await s.Contacts.AddInteractionAsync(already.Id, new("email", "outbound", "sent", "Antes", null, DateTimeOffset.UtcNow.AddHours(-1), null, null, null, null, campaign), Seller, default)).Succeeded);

        await using var s2 = await NewScope();
        var result = await s2.Contacts.BulkRegisterEmailsAsync(new([fresh.Id, replied.Id, already.Id, blocked.Id, missing, fresh.Id], Mail(campaign)), Seller, default);
        Assert.True(result.Succeeded, result.Error?.Detail);
        Assert.Equal((2, 2, 1), (result.Value!.Created, result.Value.Skipped, result.Value.Errors));
        Assert.Equal(["created", "created", "skipped", "skipped", "error"], result.Value.Items.Select(x => x.Result));
        Assert.Equal(["duplicate_campaign_email", "contact_blocked", "contact_not_found"], result.Value.Items.Where(x => x.Code is not null).Select(x => x.Code));

        await using var s3 = await NewScope();
        Assert.Equal("contacted", (await s3.Contacts.GetAsync(fresh.Id, default)).Value!.LifecycleStatus);
        Assert.Equal("replied", (await s3.Contacts.GetAsync(replied.Id, default)).Value!.LifecycleStatus); // no retrocede

        await using var s4 = await NewScope();
        Assert.Contains("contactIds", (await s4.Contacts.BulkRegisterEmailsAsync(new([], Mail(campaign)), Seller, default)).Error!.Errors!.Keys);
        Assert.Contains("email.subject", (await s4.Contacts.BulkRegisterEmailsAsync(new([fresh.Id], Mail(campaign) with { Subject = " " }), Seller, default)).Error!.Errors!.Keys);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Bulk_email_saves_nothing_when_the_transaction_fails()
    {
        var a = await Create(Input($"{Unique("t1")}@tx.test"));
        var b = await Create(Input($"{Unique("t2")}@tx.test"));
        await using var s = await NewScope();
        var failing = FailingSave.Wrap(s.Repository);
        var service = new ContactService(failing, Options, TimeProvider.System);
        var result = await service.BulkRegisterEmailsAsync(new([a.Id, b.Id], Mail(Unique("tx"))), Seller, default);
        Assert.Equal((0, 0, 2), (result.Value!.Created, result.Value.Skipped, result.Value.Errors));
        Assert.All(result.Value.Items, x => Assert.Equal("not_saved", x.Code));

        await using var s2 = await NewScope();
        Assert.False(await s2.Db.Interactions.AnyAsync(x => x.ContactId == a.Id || x.ContactId == b.Id));
        Assert.Equal("new", (await s2.Contacts.GetAsync(a.Id, default)).Value!.LifecycleStatus);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Import_matches_event_written_with_its_edition()
    {
        var name = Unique("Vitrina ");
        await using var s = await NewScope();
        var created = await Events(s).CreateEventAsync(EventIn(name, edition: 2029), Seller, default);
        await using var s2 = await NewScope();
        Assert.Equal(created.Value!.Id, await s2.Repository.FindEventIdByNameAsync(Normalize.Name($"{name} 2029"), default));
        Assert.Equal(created.Value.Id, await s2.Repository.FindEventIdByNameAsync(Normalize.Name(name), default));
        Assert.Null(await s2.Repository.FindEventIdByNameAsync(Normalize.Name($"{name} 2030"), default));
    }

    /// <summary>Repositorio real cuyo SaveAsync falla, para comprobar que el registro masivo no deja nada a medias.</summary>
    public class FailingSave : DispatchProxy
    {
        private ILeadsRepository _inner = null!;
        public static ILeadsRepository Wrap(ILeadsRepository inner)
        {
            var proxy = Create<ILeadsRepository, FailingSave>();
            ((FailingSave)(object)proxy)._inner = inner;
            return proxy;
        }
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method!.Name == nameof(ILeadsRepository.SaveAsync) ? Task.FromResult(SaveStatus.ConstraintViolation) : method.Invoke(_inner, args);
    }
}
