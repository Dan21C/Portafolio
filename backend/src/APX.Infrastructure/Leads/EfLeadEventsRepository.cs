using APX.Application.Catalog;
using APX.Application.Leads;
using APX.Domain.Leads;
using APX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace APX.Infrastructure.Leads;

public sealed class EfLeadEventsRepository(ApxDbContext db) : ILeadEventsRepository
{
    // ---------- Sedes ----------

    public async Task<PagedResult<VenueDto>> GetVenuesAsync(VenueQuery q, CancellationToken ct)
    {
        var query = db.Venues.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var p = $"%{q.Search.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.Name, p) || (x.City != null && EF.Functions.ILike(x.City, p)));
        }
        var total = await query.LongCountAsync(ct);
        var rows = await VenueRows(query.OrderBy(x => x.Name).ThenBy(x => x.City).ThenBy(x => x.Id).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new(rows.Select(ToDto).ToList(), q.Page, q.PageSize, total, (int)Math.Ceiling(total / (double)q.PageSize));
    }

    public async Task<VenueDto?> GetVenueAsync(Guid id, CancellationToken ct) =>
        (await VenueRows(db.Venues.AsNoTracking().Where(x => x.Id == id)).ToListAsync(ct)).Select(ToDto).SingleOrDefault();

    private sealed record VenueRow(Venue Venue, int EventCount);
    private IQueryable<VenueRow> VenueRows(IQueryable<Venue> query) =>
        query.Select(x => new VenueRow(x, db.LeadEvents.Count(e => e.VenueId == x.Id)));
    private static VenueDto ToDto(VenueRow r) =>
        new(r.Venue.Id, r.Venue.Name, r.Venue.City, r.Venue.Country, r.Venue.Address, r.Venue.Capacity, r.Venue.Website, r.Venue.Notes, r.EventCount, r.Venue.CreatedAt, r.Venue.UpdatedAt, r.Venue.Version.ToString());

    public Task<Venue?> GetVenueForUpdateAsync(Guid id, CancellationToken ct) => db.Venues.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<bool> VenueNameInUseAsync(string normalizedName, string? city, Guid? exceptId, CancellationToken ct) =>
        db.Venues.AnyAsync(x => x.NormalizedName == normalizedName && (city == null ? x.City == null : x.City != null && x.City.ToLower() == city.ToLower()) && x.Id != exceptId, ct);
    /// <summary>Incluye los eventos borrados: la llave foránea sigue apuntando a la sede.</summary>
    public Task<int> VenueEventCountAsync(Guid id, CancellationToken ct) => db.LeadEvents.IgnoreQueryFilters().CountAsync(x => x.VenueId == id && x.DeletedAt == null, ct);
    public void Add(Venue venue) => db.Venues.Add(venue);
    public void Remove(Venue venue) => db.Venues.Remove(venue);
    public void SetExpectedVersion(Venue venue, uint version) => db.Entry(venue).Property(x => x.Version).OriginalValue = version;

    // ---------- Eventos ----------

    public async Task<PagedResult<EventListItemDto>> GetEventsAsync(EventQuery q, CancellationToken ct)
    {
        var query = db.LeadEvents.AsNoTracking();
        if (LeadEnum.TryParse<EventStatus>(q.Status, out var status)) query = query.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(q.City)) { var city = $"%{q.City.Trim()}%"; query = query.Where(x => x.City != null && EF.Functions.ILike(x.City, city)); }
        if (!string.IsNullOrWhiteSpace(q.Search)) { var p = $"%{q.Search.Trim()}%"; query = query.Where(x => EF.Functions.ILike(x.Name, p)); }
        // Rango de fechas: eventos que se cruzan con el rango (un evento sin fin dura solo su día de inicio).
        if (q.From is { } from) query = query.Where(x => (x.EndDate ?? x.StartDate) >= from);
        if (q.To is { } to) query = query.Where(x => x.StartDate <= to);
        var total = await query.LongCountAsync(ct);
        var rows = await query.OrderBy(x => x.StartDate == null).ThenBy(x => x.StartDate).ThenBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Select(x => new { Event = x, VenueName = x.Venue != null ? x.Venue.Name : null, Contacts = db.Contacts.Count(c => c.EventId == x.Id) }).ToListAsync(ct);
        var items = rows.Select(r => new EventListItemDto(r.Event.Id, r.Event.Name, r.Event.Edition, EventRules.DisplayName(r.Event.Name, r.Event.Edition), r.Event.VenueId, r.VenueName, r.Event.City,
            r.Event.StartDate, r.Event.EndDate, r.Event.Sectors, LeadEnum.Text(r.Event.Impact), LeadEnum.Text(r.Event.Status), r.Contacts, r.Event.Version.ToString())).ToList();
        return new(items, q.Page, q.PageSize, total, (int)Math.Ceiling(total / (double)q.PageSize));
    }

    public async Task<EventDetailDto?> GetEventAsync(Guid id, CancellationToken ct)
    {
        var x = await db.LeadEvents.AsNoTracking().Include(e => e.Venue).SingleOrDefaultAsync(e => e.Id == id, ct);
        if (x is null) return null;
        var contacts = db.Contacts.AsNoTracking().Where(c => c.EventId == id);
        var summary = new EventSummaryDto(
            await contacts.CountAsync(ct),
            await contacts.CountAsync(c => c.FirstContactAt != null, ct),
            await contacts.CountAsync(c => c.LastReplyAt != null, ct),
            await db.Opportunities.AsNoTracking().CountAsync(o => o.EventId == id, ct));
        return new(x.Id, x.Name, x.Edition, EventRules.DisplayName(x.Name, x.Edition), x.VenueId, x.Venue?.Name, x.City, x.Country, x.StartDate, x.EndDate,
            x.Sectors, x.EstimatedAttendees, LeadEnum.Text(x.Impact), x.Website, LeadEnum.Text(x.Status), x.Notes, summary, x.CreatedAt, x.UpdatedAt, x.Version.ToString());
    }

    public Task<LeadEvent?> GetEventForUpdateAsync(Guid id, CancellationToken ct) => db.LeadEvents.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<bool> EventInUseByNameAsync(string normalizedName, int? edition, Guid? exceptId, CancellationToken ct) =>
        db.LeadEvents.AnyAsync(x => x.NormalizedName == normalizedName && x.Edition == edition && x.Id != exceptId, ct);

    public async Task<EventUsage> GetEventUsageAsync(Guid id, CancellationToken ct) => new(
        await db.Contacts.CountAsync(x => x.EventId == id, ct),
        await db.Opportunities.CountAsync(x => x.EventId == id, ct),
        await db.ImportBatches.CountAsync(x => x.EventId == id, ct));

    public void Add(LeadEvent leadEvent) => db.LeadEvents.Add(leadEvent);
    public void SetExpectedVersion(LeadEvent leadEvent, uint version) => db.Entry(leadEvent).Property(x => x.Version).OriginalValue = version;

    public async Task<SaveStatus> SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return SaveStatus.Saved; }
        catch (DbUpdateConcurrencyException) { return SaveStatus.Concurrency; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg)
        {
            return pg switch
            {
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_venues_name_city" } => SaveStatus.DuplicateVenue,
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_events_name_edition_city" } => SaveStatus.DuplicateEvent,
                { SqlState: PostgresErrorCodes.CheckViolation or PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation } => SaveStatus.ConstraintViolation,
                _ => throw ex,
            };
        }
    }
}
