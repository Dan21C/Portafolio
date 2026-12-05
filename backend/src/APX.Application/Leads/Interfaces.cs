using APX.Application.Catalog;
using APX.Domain.Leads;

namespace APX.Application.Leads;

public enum SaveStatus { Saved, Concurrency, DuplicateEmail, DuplicateDomain, DuplicateExternalMessage, DuplicateVenue, DuplicateEvent, ConstraintViolation }
public enum LeadReference { Source, Segment, Event, Owner, Sequence, Opportunity }
public sealed record PendingProjectRequest(Guid Id, string RequestNumber, string Name, string? Company, string Email, string Phone, string City, DateTimeOffset CreatedAt);

/// <summary>
/// Persistencia del módulo de leads. Las lecturas devuelven DTOs; las escrituras trabajan con entidades rastreadas
/// y se confirman todas juntas en <see cref="SaveAsync"/> (una sola transacción).
/// </summary>
public interface ILeadsRepository
{
    Task<PagedResult<ContactListItemDto>> GetContactsAsync(ContactQuery query, DateTimeOffset now, CancellationToken ct);
    Task<ContactDetailDto?> GetContactDetailAsync(Guid id, DateTimeOffset now, CancellationToken ct);
    Task<PagedResult<CompanyListItemDto>> GetCompaniesAsync(CompanyQuery query, CancellationToken ct);
    Task<CompanyDetailDto?> GetCompanyDetailAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<LeadOwnerDto>> GetOwnersAsync(CancellationToken ct);
    Task<IReadOnlyList<LeadSourceDto>> GetSourcesAsync(CancellationToken ct);
    Task<IReadOnlyList<LeadReferenceDto>> GetSegmentOptionsAsync(CancellationToken ct);
    Task<IReadOnlyList<LeadReferenceDto>> GetEventOptionsAsync(CancellationToken ct);
    Task<InteractionDto?> GetInteractionAsync(Guid id, CancellationToken ct);

    /// <summary>Contacto rastreado con su empresa, sus interacciones y su secuencia con los pasos.</summary>
    Task<Contact?> GetContactForUpdateAsync(Guid id, CancellationToken ct);
    /// <summary>Varios contactos rastreados (registro masivo). Los que no existen no vienen.</summary>
    Task<IReadOnlyList<Contact>> GetContactsForUpdateAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    /// <summary>Último correo saliente de la campaña por contacto, entre from y to (regla anti-duplicado).</summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> LastCampaignEmailsAsync(IReadOnlyCollection<Guid> contactIds, string campaign, DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
    /// <summary>Interacción sin rastrear, con el id de su respuesta si ya la tiene.</summary>
    Task<(Interaction Interaction, Guid? ReplyId)?> GetInteractionWithReplyAsync(Guid id, CancellationToken ct);
    Task<Contact?> FindContactByEmailAsync(string email, CancellationToken ct);
    Task<Company?> GetCompanyForUpdateAsync(Guid id, CancellationToken ct);
    Task<Company?> FindCompanyByDomainAsync(string domain, CancellationToken ct);
    Task<bool> EmailInUseAsync(string email, Guid? exceptContactId, CancellationToken ct);
    Task<bool> DomainInUseAsync(string domain, Guid? exceptCompanyId, CancellationToken ct);
    Task<Interaction?> FindInteractionAsync(InteractionChannel channel, string externalMessageId, CancellationToken ct);
    Task<bool> HasOpenOpportunityAsync(Guid contactId, CancellationToken ct);
    Task<bool> ExistsAsync(LeadReference reference, Guid id, CancellationToken ct);
    Task<Guid?> SourceIdAsync(LeadSourceType type, CancellationToken ct);
    /// <summary>Regla 12 para lotes: candidatos en el orden en que les toca recibir (el primero es el siguiente).</summary>
    Task<IReadOnlyList<Guid>> OwnerRotationAsync(CancellationToken ct);
    /// <summary>Regla 12: siguiente dueño por round-robin entre usuarios activos con rol Comercial; si no hay, el primer Admin activo.</summary>
    Task<Guid?> NextOwnerAsync(CancellationToken ct);

    void Add(Contact contact);
    void Add(Company company);
    void Add(Interaction interaction);
    void Add(Opportunity opportunity);
    void SetExpectedVersion(Contact contact, uint version);
    void SetExpectedVersion(Company company, uint version);
    Task<SaveStatus> SaveAsync(CancellationToken ct);
    /// <summary>Descarta los cambios pendientes (para seguir con el siguiente registro de un lote).</summary>
    void Reset();

    /// <summary>Evento por nombre normalizado (Normalize.Name); si hay varias ediciones, la más reciente.</summary>
    Task<Guid?> FindEventIdByNameAsync(string normalizedName, CancellationToken ct);
    Task AddImportBatchAsync(ImportBatch batch, CancellationToken ct);
    Task CompleteImportBatchAsync(Guid id, ImportBatchStatus status, ImportCounts counts, string issuesJson, DateTimeOffset now, CancellationToken ct);
    Task<ImportBatchDto?> GetImportBatchAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<ImportBatchDto>> GetImportBatchesAsync(int limit, CancellationToken ct);

    Task<IReadOnlyList<PendingProjectRequest>> GetRequestsWithoutContactAsync(Guid? requestId, CancellationToken ct);
    Task LinkRequestAsync(Guid requestId, Guid contactId, CancellationToken ct);
}
