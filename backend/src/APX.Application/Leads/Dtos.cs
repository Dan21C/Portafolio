using APX.Domain.Leads;

namespace APX.Application.Leads;

// Los enums viajan como texto snake_case (ver LeadEnum). Las fechas, en ISO 8601 con desfase.

public sealed record LeadOptions(CadencePolicy Cadence, LeadScoreWeights ScoreWeights, string DefaultPhoneCountryCode = "57")
{
    /// <summary>Remitente por defecto de los correos que se registran como enviados.</summary>
    public string DefaultSender { get; init; } = "contacto@apxtech.com.co";
}

// Empresas
public sealed record CompanyInput(string Name, string? LegalName, string? TaxId, string? Domain, string? Industry, string? SizeRange, string? Country, string? State, string? City, string? Website, string? LinkedinUrl, string? IcpFit, IReadOnlyList<string>? Technologies, string? Notes);
public sealed record UpdateCompanyDto(CompanyInput Company, string RowVersion);
public sealed record CompanyListItemDto(Guid Id, string Name, string? Domain, string? Industry, string? SizeRange, string? City, string IcpFit, int ContactCount, DateTimeOffset CreatedAt);
public sealed record CompanyContactDto(Guid Id, string DisplayName, string? Email, string? JobTitle, string LifecycleStatus, int LeadScore);
public sealed record CompanyDetailDto(Guid Id, string Name, string? LegalName, string? TaxId, string? Domain, string? Industry, string? SizeRange, string? Country, string? State, string? City, string? Website, string? LinkedinUrl, string IcpFit, IReadOnlyList<string> Technologies, string? Notes, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<CompanyContactDto> Contacts, string RowVersion);
public sealed record CompanyQuery(string? Search, string? Industry, string? IcpFit, string Sort = "name", int Page = 1, int PageSize = 20);

// Contactos
/// <summary>Campos editables del contacto. Para la empresa se usa CompanyId o, si no viene, CompanyName/CompanyDomain (se busca por dominio y si no existe se crea).</summary>
public sealed record ContactInput(
    string? FirstName, string? LastName, string? JobTitle, string? Department, string? Seniority, string? DecisionRole,
    string? Email, string? EmailStatus, int? HunterConfidence, string? Phone, bool HasWhatsapp, bool WhatsappOptIn, string? LinkedinUrl,
    Guid? CompanyId, string? CompanyName, string? CompanyDomain,
    string? ConsentStatus, string? ConsentSource, Guid? SourceId, Guid? SegmentId, Guid? EventId, Guid? OwnerId,
    string? UtmSource, string? UtmMedium, string? UtmCampaign, string? UtmContent, string? UtmTerm,
    DateTimeOffset? NextStepAt, string? NextStepNote, IReadOnlyList<string>? Tags, string? Notes, bool? MarketingConsent = null);
public sealed record UpdateContactDto(ContactInput Contact, string RowVersion);
public sealed record ChangeContactStatusDto(string Status, string? Reason, DateTimeOffset? NextStepAt, string? NextStepNote, Guid? SequenceId, string RowVersion);
/// <summary>Campaign, EventId y Sender aplican sobre todo a correos. AllowDuplicate registra aunque ya haya un correo de la misma campaña en las últimas 72 h.</summary>
public sealed record CreateInteractionDto(string Channel, string Direction, string Outcome, string? Subject, string? Content, DateTimeOffset? OccurredAt, string? ExternalMessageId, Guid? OpportunityId, DateTimeOffset? NextStepAt, string? NextStepNote,
    string? Campaign = null, Guid? EventId = null, string? Sender = null, bool AllowDuplicate = false);

public sealed record ContactQuery(string? Status, Guid? OwnerId, Guid? SegmentId, Guid? EventId, Guid? SourceId, Guid? CompanyId, bool? NeedsReview, bool? Overdue, string? Search, string Sort = "newest", int Page = 1, int PageSize = 20)
{
    /// <summary>Con Overdue: incluye los próximos pasos hasta este momento (p. ej. fin del día) en lugar de solo los ya vencidos.</summary>
    public DateTimeOffset? DueBy { get; init; }
}
public sealed record ContactListItemDto(Guid Id, string DisplayName, string? Email, string? Phone, string? JobTitle, Guid? CompanyId, string? CompanyName, string LifecycleStatus, string EmailStatus, bool NeedsReview, int LeadScore, Guid? OwnerId, string? OwnerName, Guid? SourceId, string? SourceName, int AttemptsCount, DateTimeOffset? LastContactAt, DateTimeOffset? NextStepAt, string? NextStepNote, bool IsOverdue, DateTimeOffset CreatedAt, string RowVersion);

public sealed record CompanySummaryDto(Guid Id, string Name, string? Domain, string? Industry, string? SizeRange, string IcpFit);
public sealed record InteractionDto(Guid Id, string Channel, string Direction, string Outcome, string? Subject, string? Content, DateTimeOffset OccurredAt, string? ExternalMessageId, Guid? OpportunityId, Guid? UserId, string? UserName, string CreatedByType, string? CreatedByAgent, DateTimeOffset CreatedAt,
    string? Campaign, Guid? EventId, string? EventName, string? Sender, Guid? InReplyToId);
public sealed record StatusHistoryDto(Guid Id, string? FromStatus, string ToStatus, string? Reason, string ChangedByType, Guid? ChangedByUserId, string? ChangedByUserName, string? ChangedByAgent, DateTimeOffset ChangedAt);
public sealed record OpportunitySummaryDto(Guid Id, string Title, string Stage, string? ServiceType, decimal? EstimatedValue, string Currency, DateOnly? ExpectedCloseDate, DateTimeOffset CreatedAt);
public sealed record ContactDetailDto(
    Guid Id, string DisplayName, string? FirstName, string? LastName, string? JobTitle, string? Department, string Seniority, string DecisionRole,
    string? Email, string EmailStatus, int? HunterConfidence, string? Phone, bool HasWhatsapp, bool WhatsappOptIn, DateTimeOffset? WhatsappOptInAt, string? LinkedinUrl,
    CompanySummaryDto? Company, string LifecycleStatus, string? DiscardReason, string ConsentStatus, DateTimeOffset? ConsentAt, string? ConsentSource, bool MarketingConsent, DateTimeOffset? MarketingConsentAt,
    Guid? SourceId, string? SourceName, Guid? SegmentId, Guid? EventId, Guid? OwnerId, string? OwnerName,
    string? UtmSource, string? UtmMedium, string? UtmCampaign, string? UtmContent, string? UtmTerm,
    int LeadScore, bool NeedsReview, bool IsBlocked, int AttemptsCount, DateTimeOffset? FirstContactAt, DateTimeOffset? LastContactAt, DateTimeOffset? LastReplyAt,
    DateTimeOffset? NextStepAt, string? NextStepNote, bool IsOverdue, Guid? SequenceId, int? SequenceStep, IReadOnlyList<string> Tags, string? Notes,
    IReadOnlyList<string> AllowedTransitions, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    IReadOnlyList<InteractionDto> Interactions, IReadOnlyList<StatusHistoryDto> StatusHistory, IReadOnlyList<OpportunitySummaryDto> Opportunities, string RowVersion)
{
    /// <summary>Nombre del evento con su edición (también si el evento está descartado y no sale en las opciones).</summary>
    public string? EventName { get; init; }
}

public sealed record InteractionResultDto(InteractionDto Interaction, bool Created, Guid? OpportunityId, ContactDetailDto Contact);

// Catálogos para los formularios
public sealed record LeadOwnerDto(Guid Id, string DisplayName, IReadOnlyList<string> Roles);
public sealed record LeadSourceDto(Guid Id, string Type, string Name, string? Detail, string? Campaign);
public sealed record LeadReferenceDto(Guid Id, string Name);
public sealed record LeadOptionsDto(IReadOnlyDictionary<string, IReadOnlyList<string>> Enums, IReadOnlyList<LeadSourceDto> Sources, IReadOnlyList<LeadOwnerDto> Owners, IReadOnlyList<LeadReferenceDto> Segments, IReadOnlyList<LeadReferenceDto> Events);
public sealed record ReassignContactDto(Guid OwnerId, string RowVersion);
public sealed record ContactNextStepDto(DateTimeOffset? NextStepAt, string? NextStepNote, string RowVersion);

// Alta de contactos desde fuentes automáticas (formulario web, backfill; luego CSV y agentes)
public sealed record ContactIntake(string? FirstName, string? LastName, string? Email, string? Phone, string? CompanyName, string? CompanyDomain, string? City, string? JobTitle, string ConsentSource, string? NextStepNote)
{
    /// <summary>Solo true si el formulario trae la casilla explícita "acepto recibir información comercial" marcada.</summary>
    public bool MarketingConsent { get; init; }
}
public enum IntakeOutcome { Created, Updated, Unchanged }
public sealed record IntakeResult(Guid ContactId, IntakeOutcome Outcome, bool CompanyCreated);

public sealed record BackfillItem(string RequestNumber, string Email, string Action, Guid? ContactId);
public sealed record BackfillReport(bool DryRun, int Pending, int Created, int Linked, int Failed, IReadOnlyList<BackfillItem> Items);

// Importación CSV de Hunter
public sealed record HunterImportRequest(string FileName, byte[] Content, IReadOnlyDictionary<string, string?>? Mapping, Guid? SourceId, Guid? SegmentId, Guid? EventId, string? ConsentStatus, string? Profile = null);
public sealed record ImportPreviewRowDto(int Row, IReadOnlyDictionary<string, string?> Values, IReadOnlyList<string> Issues);
public sealed record ImportPreviewDto(
    string FileName, string Profile, int IgnoredRows, int TotalRows, string Delimiter, IReadOnlyList<string> Headers, IReadOnlyDictionary<string, string?> Mapping,
    IReadOnlyList<string> UnmappedHeaders, IReadOnlyList<string> Fields, IReadOnlyList<ImportPreviewRowDto> Rows, IReadOnlyList<string> Warnings, int MaxRows);
/// <summary>Detalle de una fila. Result: "skipped", "error" o "warning" (la fila se importó con un aviso).</summary>
public sealed record ImportRowIssue(int Row, string? Email, string Result, string Reason);
public sealed record ImportCounts(int TotalRows, int Created, int Updated, int Skipped, int Errors);
public sealed record ImportBatchDto(
    Guid Id, string FileName, string Status, Guid SourceId, string? SourceName, Guid? SegmentId, Guid? EventId, Guid? CreatedBy, string? CreatedByName,
    int TotalRows, int CreatedCount, int UpdatedCount, int SkippedCount, int ErrorCount, IReadOnlyList<ImportRowIssue> Issues, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
