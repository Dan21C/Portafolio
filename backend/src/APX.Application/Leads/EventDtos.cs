using APX.Application.Catalog;
using APX.Domain.Leads;

namespace APX.Application.Leads;

// Sedes
public sealed record VenueInput(string Name, string? City, string? Country, string? Address, int? Capacity, string? Website, string? Notes);
public sealed record UpdateVenueDto(VenueInput Venue, string RowVersion);
public sealed record VenueQuery(string? Search, int Page = 1, int PageSize = 20);
public sealed record VenueDto(Guid Id, string Name, string? City, string? Country, string? Address, int? Capacity, string? Website, string? Notes, int EventCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string RowVersion);

// Eventos
public sealed record EventInput(
    string Name, int? Edition, Guid? VenueId, string? City, string? Country, DateOnly? StartDate, DateOnly? EndDate,
    IReadOnlyList<string>? Sectors, int? EstimatedAttendees, string? Impact, string? Website, string? Status, string? Notes);
public sealed record UpdateEventDto(EventInput Event, string RowVersion);
public sealed record EventQuery(string? Search, string? Status, string? City, DateOnly? From, DateOnly? To, int Page = 1, int PageSize = 20);
public sealed record EventListItemDto(Guid Id, string Name, int? Edition, string DisplayName, Guid? VenueId, string? VenueName, string? City, DateOnly? StartDate, DateOnly? EndDate,
    IReadOnlyList<string> Sectors, string? Impact, string Status, int ContactCount, string RowVersion);
/// <summary>Contactados: con al menos un contacto saliente registrado. Respondieron: con respuesta registrada.</summary>
public sealed record EventSummaryDto(int Contacts, int Contacted, int Replied, int Opportunities);
public sealed record EventDetailDto(
    Guid Id, string Name, int? Edition, string DisplayName, Guid? VenueId, string? VenueName, string? City, string? Country, DateOnly? StartDate, DateOnly? EndDate,
    IReadOnlyList<string> Sectors, int? EstimatedAttendees, string? Impact, string? Website, string Status, string? Notes,
    EventSummaryDto Summary, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string RowVersion);
/// <summary>Lo que impide borrar un evento.</summary>
public sealed record EventUsage(int Contacts, int Opportunities, int ImportBatches)
{
    public bool InUse => Contacts + Opportunities + ImportBatches > 0;
}

// Registro de correos
/// <summary>Correo saliente. Si no viene Event se usa el evento del contacto; si no viene Sender, el remitente configurado.</summary>
public sealed record SentEmailInput(string Subject, string? Campaign, Guid? EventId, DateTimeOffset? SentAt, string? Sender, string? Notes, bool AllowDuplicate = false);
public sealed record BulkSentEmailDto(IReadOnlyList<Guid> ContactIds, SentEmailInput Email);
/// <summary>Result: "created", "skipped" (regla de negocio: duplicado o no contactable) o "error".</summary>
public sealed record BulkEmailItemDto(Guid ContactId, string Result, string? Code, string? Reason, Guid? InteractionId);
public sealed record BulkEmailResultDto(int Created, int Skipped, int Errors, IReadOnlyList<BulkEmailItemDto> Items);
public sealed record MarkReplyDto(string Outcome, DateTimeOffset? RepliedAt, string? Content, DateTimeOffset? NextStepAt, string? NextStepNote);

/// <summary>Persistencia de sedes y eventos. Las escrituras se confirman en <see cref="SaveAsync"/>.</summary>
public interface ILeadEventsRepository
{
    Task<PagedResult<VenueDto>> GetVenuesAsync(VenueQuery query, CancellationToken ct);
    Task<VenueDto?> GetVenueAsync(Guid id, CancellationToken ct);
    Task<Venue?> GetVenueForUpdateAsync(Guid id, CancellationToken ct);
    Task<bool> VenueNameInUseAsync(string normalizedName, string? city, Guid? exceptId, CancellationToken ct);
    Task<int> VenueEventCountAsync(Guid id, CancellationToken ct);
    void Add(Venue venue);
    void Remove(Venue venue);
    void SetExpectedVersion(Venue venue, uint version);

    Task<PagedResult<EventListItemDto>> GetEventsAsync(EventQuery query, CancellationToken ct);
    Task<EventDetailDto?> GetEventAsync(Guid id, CancellationToken ct);
    Task<LeadEvent?> GetEventForUpdateAsync(Guid id, CancellationToken ct);
    Task<bool> EventInUseByNameAsync(string normalizedName, int? edition, Guid? exceptId, CancellationToken ct);
    Task<EventUsage> GetEventUsageAsync(Guid id, CancellationToken ct);
    void Add(LeadEvent leadEvent);
    void SetExpectedVersion(LeadEvent leadEvent, uint version);

    Task<SaveStatus> SaveAsync(CancellationToken ct);
}
