using APX.Domain.Admin;
using APX.Domain.Requests;

namespace APX.Domain.Leads;

public interface IAuditable { DateTimeOffset CreatedAt { get; set; } DateTimeOffset UpdatedAt { get; set; } }
public interface ISoftDeletable { DateTimeOffset? DeletedAt { get; set; } }

public sealed class Company : IAuditable, ISoftDeletable
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public string? TaxId { get; set; }
    /// <summary>Normalizado con <see cref="Normalize.Domain"/>. Único cuando no es nulo.</summary>
    public string? Domain { get; set; }
    public Industry? Industry { get; set; }
    public CompanySizeRange? SizeRange { get; set; }
    public string? Country { get; set; }
    public string? State { get; set; }
    public string? City { get; set; }
    public string? Website { get; set; }
    public string? LinkedinUrl { get; set; }
    public IcpFit IcpFit { get; set; } = IcpFit.Unknown;
    public List<string> Technologies { get; set; } = [];
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; private set; }
    public ICollection<Contact> Contacts { get; } = new List<Contact>();
}

public sealed class Contact : IAuditable, ISoftDeletable
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? JobTitle { get; set; }
    public Department? Department { get; set; }
    public Seniority Seniority { get; set; } = Seniority.Unknown;
    public DecisionRole DecisionRole { get; set; } = DecisionRole.Unknown;
    /// <summary>Normalizado con <see cref="Normalize.Email"/>. Único cuando no es nulo.</summary>
    public string? Email { get; set; }
    public EmailStatus EmailStatus { get; set; } = EmailStatus.NotVerified;
    public int? HunterConfidence { get; set; }
    public string? Phone { get; set; }
    public bool HasWhatsapp { get; set; }
    public bool WhatsappOptIn { get; set; }
    public DateTimeOffset? WhatsappOptInAt { get; set; }
    public string? LinkedinUrl { get; set; }
    public LifecycleStatus LifecycleStatus { get; set; } = LifecycleStatus.New;
    public string? DiscardReason { get; set; }
    public ConsentStatus ConsentStatus { get; set; } = ConsentStatus.Unknown;
    public DateTimeOffset? ConsentAt { get; set; }
    public string? ConsentSource { get; set; }
    /// <summary>Autorización explícita para recibir información comercial (casilla aparte). Distinto de <see cref="ConsentStatus"/>, que cubre atender una solicitud.</summary>
    public bool MarketingConsent { get; set; }
    public DateTimeOffset? MarketingConsentAt { get; set; }
    public Guid? SourceId { get; set; }
    public LeadSource? Source { get; set; }
    public Guid? SegmentId { get; set; }
    public Segment? Segment { get; set; }
    public Guid? EventId { get; set; }
    public LeadEvent? Event { get; set; }
    public string? UtmSource { get; set; }
    public string? UtmMedium { get; set; }
    public string? UtmCampaign { get; set; }
    public string? UtmContent { get; set; }
    public string? UtmTerm { get; set; }
    public Guid? OwnerId { get; set; }
    public AdminUser? Owner { get; set; }
    public int LeadScore { get; set; }
    /// <summary>Correo dudoso (accept_all, unknown o confianza menor a 70): requiere revisión antes de secuencias. Lo calcula <see cref="ContactRules"/>.</summary>
    public bool NeedsReview { get; set; }
    // Campos calculados por el sistema a partir de las interacciones.
    public int AttemptsCount { get; set; }
    public DateTimeOffset? FirstContactAt { get; set; }
    public DateTimeOffset? LastContactAt { get; set; }
    public DateTimeOffset? LastReplyAt { get; set; }
    public DateTimeOffset? NextStepAt { get; set; }
    public string? NextStepNote { get; set; }
    public Guid? SequenceId { get; set; }
    public Sequence? Sequence { get; set; }
    public int? SequenceStep { get; set; }
    public List<string> Tags { get; set; } = [];
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; private set; }
    public ICollection<Interaction> Interactions { get; } = new List<Interaction>();
    public ICollection<ContactStatusHistory> StatusHistory { get; } = new List<ContactStatusHistory>();
    public ICollection<Opportunity> Opportunities { get; } = new List<Opportunity>();
    public ICollection<ProjectRequest> ProjectRequests { get; } = new List<ProjectRequest>();

    private readonly List<IDomainEvent> _domainEvents = [];
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;
    public void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();

    public string DisplayName => string.Join(' ', new[] { FirstName, LastName }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } name ? name : Email ?? Phone ?? "Sin nombre";
}

public sealed class Interaction : IAuditable
{
    public Guid Id { get; set; }
    public Guid ContactId { get; set; }
    public Contact Contact { get; set; } = null!;
    public Guid? OpportunityId { get; set; }
    public Opportunity? Opportunity { get; set; }
    /// <summary>Nulo cuando la registró un agente o el sistema.</summary>
    public Guid? UserId { get; set; }
    public AdminUser? User { get; set; }
    public InteractionChannel Channel { get; set; }
    public InteractionDirection Direction { get; set; }
    public InteractionOutcome Outcome { get; set; }
    public string? Subject { get; set; }
    public string? Content { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    /// <summary>Id del mensaje en el sistema externo. Único por canal: da la idempotencia a los agentes.</summary>
    public string? ExternalMessageId { get; set; }
    public ActorType CreatedByType { get; set; } = ActorType.User;
    public string? CreatedByAgent { get; set; }
    /// <summary>Campaña o plantilla del correo. Con el contacto, es la llave de la regla anti-duplicado de 72 h.</summary>
    public string? Campaign { get; set; }
    public Guid? EventId { get; set; }
    public LeadEvent? Event { get; set; }
    /// <summary>Remitente del correo saliente (p. ej. contacto@apxtech.com.co).</summary>
    public string? Sender { get; set; }
    /// <summary>En una respuesta: el correo saliente que se está respondiendo.</summary>
    public Guid? InReplyToId { get; set; }
    public Interaction? InReplyTo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsReply => Direction == InteractionDirection.Inbound && Outcome is InteractionOutcome.RepliedPositive or InteractionOutcome.RepliedNeutral or InteractionOutcome.RepliedNegative or InteractionOutcome.MeetingBooked or InteractionOutcome.UnsubscribeRequest;
}

public sealed class Opportunity : IAuditable, ISoftDeletable
{
    public Guid Id { get; set; }
    public Guid? CompanyId { get; set; }
    public Company? Company { get; set; }
    public Guid? ContactId { get; set; }
    public Contact? Contact { get; set; }
    public Guid? OwnerId { get; set; }
    public AdminUser? Owner { get; set; }
    public string Title { get; set; } = string.Empty;
    public ServiceType? ServiceType { get; set; }
    public decimal? EstimatedValue { get; set; }
    public string Currency { get; set; } = LeadDefaults.Currency;
    public OpportunityStage Stage { get; set; } = OpportunityStage.Meeting;
    public int? Probability { get; set; }
    public DateOnly? ExpectedCloseDate { get; set; }
    public string? LostReason { get; set; }
    public Guid? EventId { get; set; }
    public LeadEvent? Event { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; private set; }
}

public sealed class LeadSource : IAuditable
{
    public Guid Id { get; set; }
    public LeadSourceType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public string? Campaign { get; set; }
    public decimal Cost { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Evento del catálogo (feria, congreso...). Tabla <c>events</c>; se llama LeadEvent para no confundirse con los eventos de dominio.</summary>
public sealed class LeadEvent : IAuditable, ISoftDeletable
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Nombre normalizado para la deduplicación (name, edition, city).</summary>
    public string NormalizedName { get; set; } = string.Empty;
    public int? Edition { get; set; }
    public string? Organizer { get; set; }
    public string? Website { get; set; }
    public EventCategory Category { get; set; } = EventCategory.Other;
    public string? Country { get; set; }
    public string? City { get; set; }
    public Guid? VenueId { get; set; }
    public Venue? Venue { get; set; }
    public EventFormat Format { get; set; } = EventFormat.InPerson;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateOnly? ExhibitorDeadline { get; set; }
    public AudienceType? AudienceType { get; set; }
    public List<string> Sectors { get; set; } = [];
    public string? AudienceProfile { get; set; }
    public int? EstimatedAttendees { get; set; }
    public int? EstimatedExhibitors { get; set; }
    public string? AttendanceSource { get; set; }
    public string? ExhibitorListUrl { get; set; }
    public int? RelevanceScore { get; set; }
    public string? RelevanceReason { get; set; }
    public List<string> Sources { get; set; } = [];
    public Confidence? Confidence { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Prospect;
    public EventImpact? Impact { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? LastVerifiedAt { get; set; }
    public ActorType CreatedByType { get; set; } = ActorType.User;
    public string? CreatedByAgent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; private set; }
}

public sealed class Venue : IAuditable
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? Address { get; set; }
    public int? Capacity { get; set; }
    public string? Website { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; private set; }
}

public sealed class Segment : IAuditable, ISoftDeletable
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? EventId { get; set; }
    public LeadEvent? Event { get; set; }
    public SegmentStatus Status { get; set; } = SegmentStatus.Draft;
    /// <summary>JSON con los filtros de búsqueda (esquema versionado, campo "version"). Se valida en Application.</summary>
    public string Filters { get; set; } = "{\"version\":1}";
    public string? MessageAngle { get; set; }
    public int? LeadCap { get; set; }
    public int Priority { get; set; }
    public Guid? SequenceId { get; set; }
    public Sequence? Sequence { get; set; }
    public Guid? ApprovedBy { get; set; }
    public AdminUser? ApprovedByUser { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public ActorType CreatedByType { get; set; } = ActorType.User;
    public string? CreatedByAgent { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public uint Version { get; private set; }
}

public sealed class Sequence : IAuditable, ISoftDeletable
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public ICollection<SequenceStep> Steps { get; } = new List<SequenceStep>();
}

public sealed class SequenceStep : IAuditable
{
    public Guid Id { get; set; }
    public Guid SequenceId { get; set; }
    public Sequence Sequence { get; set; } = null!;
    public int StepOrder { get; set; }
    public int DayOffset { get; set; }
    public InteractionChannel Channel { get; set; } = InteractionChannel.Email;
    public string? TemplateSubject { get; set; }
    public string? TemplateBody { get; set; }
    public string? AiPrompt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ContactStatusHistory
{
    public Guid Id { get; set; }
    public Guid ContactId { get; set; }
    public Contact Contact { get; set; } = null!;
    public LifecycleStatus? FromStatus { get; set; }
    public LifecycleStatus ToStatus { get; set; }
    public string? Reason { get; set; }
    public ActorType ChangedByType { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public AdminUser? ChangedByUser { get; set; }
    public string? ChangedByAgent { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
}

public sealed class ImportBatch : IAuditable
{
    public Guid Id { get; set; }
    public Guid SourceId { get; set; }
    public LeadSource Source { get; set; } = null!;
    public string FileName { get; set; } = string.Empty;
    public ImportBatchStatus Status { get; set; } = ImportBatchStatus.Pending;
    public int TotalRows { get; set; }
    public int CreatedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int SkippedCount { get; set; }
    public int ErrorCount { get; set; }
    /// <summary>JSON con el detalle por fila de omitidos y errores.</summary>
    public string Errors { get; set; } = "[]";
    public Guid? CreatedBy { get; set; }
    public AdminUser? CreatedByUser { get; set; }
    public Guid? SegmentId { get; set; }
    public Segment? Segment { get; set; }
    public Guid? EventId { get; set; }
    public LeadEvent? Event { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Servicio externo (agente, n8n) que usa la API con una key. Solo se guarda el hash de la key.</summary>
public sealed class ApiClient : IAuditable
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    /// <summary>Primeros caracteres de la key, para reconocerla en la UI sin guardarla completa.</summary>
    public string KeyPrefix { get; set; } = string.Empty;
    public List<string> Scopes { get; set; } = [];
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? LastUsedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Solo estructura en esta fase: el envío se implementará después.</summary>
public sealed class OutboundWebhook : IAuditable
{
    public Guid Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public List<string> Events { get; set; } = [];
    public string SecretHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public static class LeadDefaults
{
    public const string Currency = "COP";
    public const string TimeZoneId = "America/Bogota";
}

public static class ApiScopes
{
    public const string EventsWrite = "events:write";
    public const string SegmentsRead = "segments:read";
    public const string SegmentsWrite = "segments:write";
    public const string ContactsRead = "contacts:read";
    public const string ContactsWrite = "contacts:write";
    public const string InteractionsWrite = "interactions:write";
    public const string JobsRun = "jobs:run";
    public static readonly IReadOnlyList<string> All = [EventsWrite, SegmentsRead, SegmentsWrite, ContactsRead, ContactsWrite, InteractionsWrite, JobsRun];
}
