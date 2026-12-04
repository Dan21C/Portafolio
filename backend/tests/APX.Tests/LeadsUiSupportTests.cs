using APX.Application.Leads;
using APX.Domain.Leads;

namespace APX.Tests;

/// <summary>Operaciones que usa la UI de la fase 4: reasignar, próximo paso, pendientes de hoy y opciones.</summary>
public sealed partial class LeadsApplicationTests
{
    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Reassign_and_next_step_use_row_version_and_rule_7()
    {
        var contact = await Create(Input($"{Unique("ui")}@ui.test"));
        await using var s = await NewScope();
        var reassigned = await s.Contacts.ReassignAsync(contact.Id, new(BaseSalesUserId, contact.RowVersion), default);
        Assert.True(reassigned.Succeeded, reassigned.Error?.Detail);
        Assert.Equal(BaseSalesUserId, reassigned.Value!.OwnerId);

        await using var s2 = await NewScope();
        var stale = await s2.Contacts.ReassignAsync(contact.Id, new(BaseSalesUserId, contact.RowVersion), default);
        Assert.Equal("concurrency_conflict", stale.Error!.Code);

        await using var s3 = await NewScope();
        var missing = await s3.Contacts.SetNextStepAsync(contact.Id, new(null, "Llamar", reassigned.Value.RowVersion), default);
        Assert.Contains("nextStepAt", missing.Error!.Errors!.Keys);
        var when = DateTimeOffset.UtcNow.AddDays(3);
        await using var s4 = await NewScope();
        var updated = await s4.Contacts.SetNextStepAsync(contact.Id, new(when, "Llamar", reassigned.Value.RowVersion), default);
        Assert.True(updated.Succeeded, updated.Error?.Detail);
        Assert.Equal(("Llamar", when.ToUnixTimeSeconds()), (updated.Value!.NextStepNote, updated.Value.NextStepAt!.Value.ToUnixTimeSeconds()));

        await using var s5 = await NewScope();
        var list = await s5.Contacts.ListAsync(new ContactQuery(null, null, null, null, null, null, null, null, contact.Email, "newest", 1, 5), default);
        Assert.Equal(updated.Value.RowVersion, Assert.Single(list.Value!.Items).RowVersion);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task My_pending_includes_steps_due_later_today()
    {
        var contact = await Create(Input($"{Unique("hoy")}@ui.test"));
        var zone = ContactRules.BogotaTimeZone();
        var endOfToday = new DateTimeOffset(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date.AddDays(1).AddMinutes(-1), zone.BaseUtcOffset);
        await using (var s = await NewScope())
        {
            var owner = await s.Contacts.ReassignAsync(contact.Id, new(BaseSalesUserId, contact.RowVersion), default);
            if (endOfToday <= DateTimeOffset.UtcNow) return; // último minuto del día: no hay "más tarde hoy"
            Assert.True((await s.Contacts.SetNextStepAsync(contact.Id, new(endOfToday, "Hoy", owner.Value!.RowVersion), default)).Succeeded);
        }
        await using var s2 = await NewScope();
        Assert.True((await s2.Contacts.OverdueAsync(BaseSalesUserId, 1, 50, default, includeToday: true)).Succeeded);
        var query = new ContactQuery(null, BaseSalesUserId, null, null, null, null, null, true, contact.Email, "next_step", 1, 10);
        var overdue = await s2.Contacts.ListAsync(query, default);
        var today = await s2.Contacts.ListAsync(query with { DueBy = endOfToday.AddMinutes(1) }, default);
        Assert.Empty(overdue.Value!.Items);
        var item = Assert.Single(today.Value!.Items);
        Assert.False(item.IsOverdue); // vence hoy, todavía no está vencido
    }
}
