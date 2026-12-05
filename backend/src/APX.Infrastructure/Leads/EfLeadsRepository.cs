using APX.Application.Authentication;
using APX.Application.Catalog;
using APX.Application.Leads;
using APX.Domain.Admin;
using APX.Domain.Leads;
using APX.Application.Leads.Import;
using APX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace APX.Infrastructure.Leads;

public sealed class EfLeadsRepository(ApxDbContext db) : ILeadsRepository
{
    private static readonly LifecycleStatus[] Active = ContactLifecycle.ActiveStatuses.ToArray();

    public async Task<PagedResult<ContactListItemDto>> GetContactsAsync(ContactQuery q, DateTimeOffset now, CancellationToken ct)
    {
        var query = db.Contacts.AsNoTracking();
        if (LeadEnum.TryParse<LifecycleStatus>(q.Status, out var status)) query = query.Where(x => x.LifecycleStatus == status);
        if (q.OwnerId is { } owner) query = query.Where(x => x.OwnerId == owner);
        if (q.SegmentId is { } segment) query = query.Where(x => x.SegmentId == segment);
        if (q.EventId is { } leadEvent) query = query.Where(x => x.EventId == leadEvent);
        if (q.SourceId is { } source) query = query.Where(x => x.SourceId == source);
        if (q.CompanyId is { } company) query = query.Where(x => x.CompanyId == company);
        if (q.NeedsReview is { } review) query = query.Where(x => x.NeedsReview == review);
        var dueBy = (q.DueBy ?? now).ToUniversalTime();
        if (q.Overdue == true) query = query.Where(x => Active.Contains(x.LifecycleStatus) && x.NextStepAt != null && x.NextStepAt <= dueBy);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var p = $"%{q.Search.Trim()}%";
            query = query.Where(x => (x.FirstName != null && EF.Functions.ILike(x.FirstName, p)) || (x.LastName != null && EF.Functions.ILike(x.LastName, p))
                || (x.Email != null && EF.Functions.ILike(x.Email, p)) || (x.Phone != null && EF.Functions.ILike(x.Phone, p))
                || (x.JobTitle != null && EF.Functions.ILike(x.JobTitle, p)) || (x.Company != null && EF.Functions.ILike(x.Company.Name, p)));
        }
        var total = await query.LongCountAsync(ct);
        query = q.Sort switch
        {
            "oldest" => query.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id),
            "name" => query.OrderBy(x => x.FirstName).ThenBy(x => x.LastName).ThenBy(x => x.Id),
            "score" => query.OrderByDescending(x => x.LeadScore).ThenByDescending(x => x.CreatedAt).ThenBy(x => x.Id),
            "next_step" => query.OrderBy(x => x.NextStepAt == null).ThenBy(x => x.NextStepAt).ThenBy(x => x.Id),
            "last_contact" => query.OrderBy(x => x.LastContactAt == null).ThenByDescending(x => x.LastContactAt).ThenBy(x => x.Id),
            _ => query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id),
        };
        var rows = await query.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).Select(x => new
        {
            x.Id, x.FirstName, x.LastName, x.Email, x.Phone, x.JobTitle, x.CompanyId, CompanyName = x.Company != null ? x.Company.Name : null, x.LifecycleStatus, x.EmailStatus, x.NeedsReview, x.LeadScore,
            x.OwnerId, OwnerName = x.Owner != null ? x.Owner.DisplayName : null, x.SourceId, SourceName = x.Source != null ? x.Source.Name : null, x.AttemptsCount, x.LastContactAt, x.NextStepAt, x.NextStepNote, x.CreatedAt, x.Version,
        }).ToListAsync(ct);
        var items = rows.Select(x => new ContactListItemDto(x.Id, DisplayName(x.FirstName, x.LastName, x.Email, x.Phone), x.Email, x.Phone, x.JobTitle, x.CompanyId, x.CompanyName,
            LeadEnum.Text(x.LifecycleStatus), LeadEnum.Text(x.EmailStatus), x.NeedsReview, x.LeadScore, x.OwnerId, x.OwnerName, x.SourceId, x.SourceName, x.AttemptsCount, x.LastContactAt,
            x.NextStepAt, x.NextStepNote, ContactLifecycle.ActiveStatuses.Contains(x.LifecycleStatus) && x.NextStepAt <= now, x.CreatedAt, x.Version.ToString())).ToList();
        return new(items, q.Page, q.PageSize, total, (int)Math.Ceiling(total / (double)q.PageSize));
    }

    public async Task<ContactDetailDto?> GetContactDetailAsync(Guid id, DateTimeOffset now, CancellationToken ct)
    {
        var c = await db.Contacts.AsNoTracking().Include(x => x.Company).Include(x => x.Owner).Include(x => x.Source).Include(x => x.Event).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return null;
        var interactions = await db.Interactions.AsNoTracking().Where(x => x.ContactId == id).OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.CreatedAt)
            .Select(x => new { x.Id, x.Channel, x.Direction, x.Outcome, x.Subject, x.Content, x.OccurredAt, x.ExternalMessageId, x.OpportunityId, x.UserId, UserName = x.User != null ? x.User.DisplayName : null, x.CreatedByType, x.CreatedByAgent, x.CreatedAt,
                x.Campaign, x.EventId, EventName = x.Event != null ? x.Event.Name : null, EventEdition = x.Event != null ? x.Event.Edition : null, x.Sender, x.InReplyToId }).ToListAsync(ct);
        var history = await db.ContactStatusHistory.AsNoTracking().Where(x => x.ContactId == id).OrderByDescending(x => x.ChangedAt)
            .Select(x => new { x.Id, x.FromStatus, x.ToStatus, x.Reason, x.ChangedByType, x.ChangedByUserId, UserName = x.ChangedByUser != null ? x.ChangedByUser.DisplayName : null, x.ChangedByAgent, x.ChangedAt }).ToListAsync(ct);
        var opportunities = await db.Opportunities.AsNoTracking().Where(x => x.ContactId == id).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        return new ContactDetailDto(
            c.Id, c.DisplayName, c.FirstName, c.LastName, c.JobTitle, LeadEnum.Text(c.Department), LeadEnum.Text(c.Seniority), LeadEnum.Text(c.DecisionRole),
            c.Email, LeadEnum.Text(c.EmailStatus), c.HunterConfidence, c.Phone, c.HasWhatsapp, c.WhatsappOptIn, c.WhatsappOptInAt, c.LinkedinUrl,
            c.Company is { } company ? new CompanySummaryDto(company.Id, company.Name, company.Domain, LeadEnum.Text(company.Industry), LeadEnum.Text(company.SizeRange), LeadEnum.Text(company.IcpFit)) : null,
            LeadEnum.Text(c.LifecycleStatus), c.DiscardReason, LeadEnum.Text(c.ConsentStatus), c.ConsentAt, c.ConsentSource, c.MarketingConsent, c.MarketingConsentAt,
            c.SourceId, c.Source?.Name, c.SegmentId, c.EventId, c.OwnerId, c.Owner?.DisplayName,
            c.UtmSource, c.UtmMedium, c.UtmCampaign, c.UtmContent, c.UtmTerm,
            c.LeadScore, c.NeedsReview, ContactRules.IsBlocked(c), c.AttemptsCount, c.FirstContactAt, c.LastContactAt, c.LastReplyAt,
            c.NextStepAt, c.NextStepNote, ContactRules.IsOverdue(c, now), c.SequenceId, c.SequenceStep, c.Tags, c.Notes,
            ContactLifecycle.AllowedFrom(c.LifecycleStatus).Select(LeadEnum.Text).ToList(), c.CreatedAt, c.UpdatedAt,
            interactions.Select(x => new InteractionDto(x.Id, LeadEnum.Text(x.Channel), LeadEnum.Text(x.Direction), LeadEnum.Text(x.Outcome), x.Subject, x.Content, x.OccurredAt, x.ExternalMessageId, x.OpportunityId, x.UserId, x.UserName, LeadEnum.Text(x.CreatedByType), x.CreatedByAgent, x.CreatedAt,
                x.Campaign, x.EventId, x.EventName is null ? null : EventRules.DisplayName(x.EventName, x.EventEdition), x.Sender, x.InReplyToId)).ToList(),
            history.Select(x => new StatusHistoryDto(x.Id, LeadEnum.Text(x.FromStatus), LeadEnum.Text(x.ToStatus), x.Reason, LeadEnum.Text(x.ChangedByType), x.ChangedByUserId, x.UserName, x.ChangedByAgent, x.ChangedAt)).ToList(),
            opportunities.Select(x => new OpportunitySummaryDto(x.Id, x.Title, LeadEnum.Text(x.Stage), LeadEnum.Text(x.ServiceType), x.EstimatedValue, x.Currency, x.ExpectedCloseDate, x.CreatedAt)).ToList(),
            c.Version.ToString()) { EventName = c.Event is null ? null : EventRules.DisplayName(c.Event.Name, c.Event.Edition) };
    }

    public async Task<PagedResult<CompanyListItemDto>> GetCompaniesAsync(CompanyQuery q, CancellationToken ct)
    {
        var query = db.Companies.AsNoTracking();
        if (LeadEnum.TryParse<Industry>(q.Industry, out var industry)) query = query.Where(x => x.Industry == industry);
        if (LeadEnum.TryParse<IcpFit>(q.IcpFit, out var icp)) query = query.Where(x => x.IcpFit == icp);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var p = $"%{q.Search.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.Name, p) || (x.Domain != null && EF.Functions.ILike(x.Domain, p)) || (x.LegalName != null && EF.Functions.ILike(x.LegalName, p)) || (x.TaxId != null && EF.Functions.ILike(x.TaxId, p)));
        }
        var total = await query.LongCountAsync(ct);
        query = q.Sort switch { "newest" => query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id), "oldest" => query.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id), _ => query.OrderBy(x => x.Name).ThenBy(x => x.Id) };
        var rows = await query.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Select(x => new { x.Id, x.Name, x.Domain, x.Industry, x.SizeRange, x.City, x.IcpFit, ContactCount = x.Contacts.Count(), x.CreatedAt }).ToListAsync(ct);
        var items = rows.Select(x => new CompanyListItemDto(x.Id, x.Name, x.Domain, LeadEnum.Text(x.Industry), LeadEnum.Text(x.SizeRange), x.City, LeadEnum.Text(x.IcpFit), x.ContactCount, x.CreatedAt)).ToList();
        return new(items, q.Page, q.PageSize, total, (int)Math.Ceiling(total / (double)q.PageSize));
    }

    public async Task<CompanyDetailDto?> GetCompanyDetailAsync(Guid id, CancellationToken ct)
    {
        var x = await db.Companies.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        if (x is null) return null;
        var contacts = await db.Contacts.AsNoTracking().Where(c => c.CompanyId == id).OrderBy(c => c.FirstName).ThenBy(c => c.LastName)
            .Select(c => new { c.Id, c.FirstName, c.LastName, c.Email, c.Phone, c.JobTitle, c.LifecycleStatus, c.LeadScore }).ToListAsync(ct);
        return new(x.Id, x.Name, x.LegalName, x.TaxId, x.Domain, LeadEnum.Text(x.Industry), LeadEnum.Text(x.SizeRange), x.Country, x.State, x.City, x.Website, x.LinkedinUrl, LeadEnum.Text(x.IcpFit), x.Technologies, x.Notes, x.CreatedAt, x.UpdatedAt,
            contacts.Select(c => new CompanyContactDto(c.Id, DisplayName(c.FirstName, c.LastName, c.Email, c.Phone), c.Email, c.JobTitle, LeadEnum.Text(c.LifecycleStatus), c.LeadScore)).ToList(), x.Version.ToString());
    }

    public async Task<IReadOnlyList<LeadOwnerDto>> GetOwnersAsync(CancellationToken ct)
    {
        var users = await db.AdminUsers.AsNoTracking().Where(x => x.Status == AdminUserStatus.Active)
            .Select(x => new { x.Id, x.DisplayName, Roles = x.UserRoles.Select(r => r.Role.Name).ToList() }).ToListAsync(ct);
        return users.Where(x => AdminPermissions.ForRoles(x.Roles).Contains(AdminPermissions.LeadsWrite)).OrderBy(x => x.DisplayName).Select(x => new LeadOwnerDto(x.Id, x.DisplayName, x.Roles)).ToList();
    }

    public async Task<IReadOnlyList<LeadReferenceDto>> GetSegmentOptionsAsync(CancellationToken ct) =>
        await db.Segments.AsNoTracking().Where(x => x.Status != SegmentStatus.Archived).OrderBy(x => x.Name).Select(x => new LeadReferenceDto(x.Id, x.Name)).ToListAsync(ct);

    public async Task<IReadOnlyList<LeadReferenceDto>> GetEventOptionsAsync(CancellationToken ct) =>
        (await db.LeadEvents.AsNoTracking().Where(x => x.Status != EventStatus.Discarded).OrderByDescending(x => x.StartDate).ThenBy(x => x.Name).Take(200)
            .Select(x => new { x.Id, x.Name, x.Edition }).ToListAsync(ct)).Select(x => new LeadReferenceDto(x.Id, EventRules.DisplayName(x.Name, x.Edition))).ToList();

    public async Task<IReadOnlyList<LeadSourceDto>> GetSourcesAsync(CancellationToken ct) =>
        (await db.LeadSources.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct)).Select(x => new LeadSourceDto(x.Id, LeadEnum.Text(x.Type), x.Name, x.Detail, x.Campaign)).ToList();

    public async Task<InteractionDto?> GetInteractionAsync(Guid id, CancellationToken ct)
    {
        var x = await db.Interactions.AsNoTracking().Include(i => i.User).Include(i => i.Event).SingleOrDefaultAsync(i => i.Id == id, ct);
        return x is null ? null : new InteractionDto(x.Id, LeadEnum.Text(x.Channel), LeadEnum.Text(x.Direction), LeadEnum.Text(x.Outcome), x.Subject, x.Content, x.OccurredAt, x.ExternalMessageId, x.OpportunityId, x.UserId, x.User?.DisplayName, LeadEnum.Text(x.CreatedByType), x.CreatedByAgent, x.CreatedAt,
            x.Campaign, x.EventId, x.Event is null ? null : EventRules.DisplayName(x.Event.Name, x.Event.Edition), x.Sender, x.InReplyToId);
    }

    private IQueryable<Contact> ContactsForUpdate => db.Contacts.Include(x => x.Company).Include(x => x.Interactions).Include(x => x.Sequence!).ThenInclude(s => s.Steps).AsSplitQuery();
    public Task<Contact?> GetContactForUpdateAsync(Guid id, CancellationToken ct) => ContactsForUpdate.SingleOrDefaultAsync(x => x.Id == id, ct);
    public async Task<IReadOnlyList<Contact>> GetContactsForUpdateAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => await ContactsForUpdate.Where(x => ids.Contains(x.Id)).ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> LastCampaignEmailsAsync(IReadOnlyCollection<Guid> contactIds, string campaign, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        var (start, end) = (from.ToUniversalTime(), to.ToUniversalTime());
        var rows = await db.Interactions.AsNoTracking()
            .Where(x => contactIds.Contains(x.ContactId) && x.Channel == InteractionChannel.Email && x.Direction == InteractionDirection.Outbound && x.Campaign != null
                && x.Campaign.ToLower() == campaign.ToLower() && x.OccurredAt > start && x.OccurredAt < end)
            .GroupBy(x => x.ContactId).Select(g => new { ContactId = g.Key, Last = g.Max(x => x.OccurredAt) }).ToListAsync(ct);
        return rows.ToDictionary(x => x.ContactId, x => x.Last);
    }

    public async Task<(Interaction Interaction, Guid? ReplyId)?> GetInteractionWithReplyAsync(Guid id, CancellationToken ct)
    {
        var interaction = await db.Interactions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (interaction is null) return null;
        var reply = await db.Interactions.AsNoTracking().Where(x => x.InReplyToId == id).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);
        return (interaction, reply);
    }
    public Task<Contact?> FindContactByEmailAsync(string email, CancellationToken ct) => ContactsForUpdate.SingleOrDefaultAsync(x => x.Email == email, ct);
    public Task<Company?> GetCompanyForUpdateAsync(Guid id, CancellationToken ct) => db.Companies.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<Company?> FindCompanyByDomainAsync(string domain, CancellationToken ct) => db.Companies.SingleOrDefaultAsync(x => x.Domain == domain, ct);
    public Task<bool> EmailInUseAsync(string email, Guid? exceptContactId, CancellationToken ct) => db.Contacts.AnyAsync(x => x.Email == email && x.Id != exceptContactId, ct);
    public Task<bool> DomainInUseAsync(string domain, Guid? exceptCompanyId, CancellationToken ct) => db.Companies.AnyAsync(x => x.Domain == domain && x.Id != exceptCompanyId, ct);
    public Task<Interaction?> FindInteractionAsync(InteractionChannel channel, string externalMessageId, CancellationToken ct) => db.Interactions.AsNoTracking().SingleOrDefaultAsync(x => x.Channel == channel && x.ExternalMessageId == externalMessageId, ct);
    public Task<bool> HasOpenOpportunityAsync(Guid contactId, CancellationToken ct) => db.Opportunities.AnyAsync(x => x.ContactId == contactId && x.Stage != OpportunityStage.Won && x.Stage != OpportunityStage.Lost, ct);

    public Task<bool> ExistsAsync(LeadReference reference, Guid id, CancellationToken ct) => reference switch
    {
        LeadReference.Source => db.LeadSources.AnyAsync(x => x.Id == id, ct),
        LeadReference.Segment => db.Segments.AnyAsync(x => x.Id == id, ct),
        LeadReference.Event => db.LeadEvents.AnyAsync(x => x.Id == id, ct),
        LeadReference.Owner => db.AdminUsers.AnyAsync(x => x.Id == id && x.Status == AdminUserStatus.Active, ct),
        LeadReference.Sequence => db.Sequences.AnyAsync(x => x.Id == id && x.IsActive, ct),
        LeadReference.Opportunity => db.Opportunities.AnyAsync(x => x.Id == id, ct),
        _ => Task.FromResult(false),
    };

    public async Task<Guid?> SourceIdAsync(LeadSourceType type, CancellationToken ct) =>
        await db.LeadSources.Where(x => x.Type == type).OrderBy(x => x.CreatedAt).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> OwnerRotationAsync(CancellationToken ct)
    {
        var candidates = await ActiveUsersInRole(AdminPermissions.SalesRole, ct);
        if (candidates.Count == 0) return (await ActiveUsersInRole("Admin", ct)).Take(1).ToList();
        if (await NextOwnerAsync(ct) is not { } next) return candidates;
        var start = candidates.IndexOf(next);
        return candidates.Skip(start).Concat(candidates.Take(start)).ToList();
    }

    public async Task<Guid?> NextOwnerAsync(CancellationToken ct)
    {
        var candidates = await ActiveUsersInRole(AdminPermissions.SalesRole, ct);
        if (candidates.Count == 0) return (await ActiveUsersInRole("Admin", ct)).Cast<Guid?>().FirstOrDefault();
        if (candidates.Count == 1) return candidates[0];
        // Round-robin sin estado extra: le toca al siguiente de quien recibió el último contacto asignado.
        var last = await db.Contacts.IgnoreQueryFilters().Where(x => x.OwnerId != null && candidates.Contains(x.OwnerId.Value))
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Select(x => x.OwnerId).FirstOrDefaultAsync(ct);
        var index = last is { } owner ? candidates.IndexOf(owner) : -1;
        return candidates[(index + 1) % candidates.Count];
    }

    private Task<List<Guid>> ActiveUsersInRole(string role, CancellationToken ct) =>
        db.AdminUsers.Where(x => x.Status == AdminUserStatus.Active && x.UserRoles.Any(r => r.Role.Name == role)).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Select(x => x.Id).ToListAsync(ct);

    public void Add(Contact contact) => db.Contacts.Add(contact);
    public void Add(Company company) => db.Companies.Add(company);
    public void Add(Interaction interaction) => db.Interactions.Add(interaction);
    public void Add(Opportunity opportunity) => db.Opportunities.Add(opportunity);
    public void SetExpectedVersion(Contact contact, uint version) => db.Entry(contact).Property(x => x.Version).OriginalValue = version;
    public void SetExpectedVersion(Company company, uint version) => db.Entry(company).Property(x => x.Version).OriginalValue = version;

    public async Task<SaveStatus> SaveAsync(CancellationToken ct)
    {
        TrackNewHistory();
        try
        {
            await db.SaveChangesAsync(ct);
            foreach (var entry in db.ChangeTracker.Entries<Contact>()) entry.Entity.ClearDomainEvents();
            return SaveStatus.Saved;
        }
        catch (DbUpdateConcurrencyException) { return SaveStatus.Concurrency; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg)
        {
            return pg switch
            {
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_contacts_email" } => SaveStatus.DuplicateEmail,
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_companies_domain" } => SaveStatus.DuplicateDomain,
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_interactions_channel_external_message_id" } => SaveStatus.DuplicateExternalMessage,
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_venues_name_city" } => SaveStatus.DuplicateVenue,
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_events_name_edition_city" } => SaveStatus.DuplicateEvent,
                { SqlState: PostgresErrorCodes.CheckViolation or PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation } => SaveStatus.ConstraintViolation,
                _ => throw ex,
            };
        }
    }

    /// <summary>
    /// El historial de estados lo agrega el dominio a la colección del contacto con Id ya asignado; EF lo tomaría como una
    /// fila existente. Aquí se marca como nuevo antes de guardar.
    /// </summary>
    private void TrackNewHistory()
    {
        var auto = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            foreach (var contact in db.ChangeTracker.Entries<Contact>().Select(x => x.Entity).ToList())
                foreach (var history in contact.StatusHistory)
                    if (db.Entry(history).State is EntityState.Detached) db.ContactStatusHistory.Add(history);
        }
        finally { db.ChangeTracker.AutoDetectChangesEnabled = auto; }
    }

    public void Reset() => db.ChangeTracker.Clear();

    /// <summary>Acepta el nombre solo ("ANATO") o con la edición al final ("ANATO 2027"), que es como lo escriben en las hojas.</summary>
    public async Task<Guid?> FindEventIdByNameAsync(string normalizedName, CancellationToken ct)
    {
        var query = db.LeadEvents.AsNoTracking().Where(x => x.NormalizedName == normalizedName);
        var parts = normalizedName.Split(' ');
        if (parts.Length > 1 && int.TryParse(parts[^1], out var edition))
        {
            var name = string.Join(' ', parts[..^1]);
            query = db.LeadEvents.AsNoTracking().Where(x => x.NormalizedName == normalizedName || (x.NormalizedName == name && x.Edition == edition));
        }
        return await query.OrderByDescending(x => x.StartDate).ThenByDescending(x => x.CreatedAt).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);
    }

    public async Task AddImportBatchAsync(ImportBatch batch, CancellationToken ct)
    {
        db.ImportBatches.Add(batch);
        await db.SaveChangesAsync(ct);
        db.Entry(batch).State = EntityState.Detached;
    }

    public Task CompleteImportBatchAsync(Guid id, ImportBatchStatus status, ImportCounts counts, string issuesJson, DateTimeOffset now, CancellationToken ct) =>
        db.ImportBatches.Where(x => x.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.Status, status).SetProperty(x => x.TotalRows, counts.TotalRows).SetProperty(x => x.CreatedCount, counts.Created)
            .SetProperty(x => x.UpdatedCount, counts.Updated).SetProperty(x => x.SkippedCount, counts.Skipped).SetProperty(x => x.ErrorCount, counts.Errors)
            .SetProperty(x => x.Errors, issuesJson).SetProperty(x => x.UpdatedAt, now), ct);

    public async Task<ImportBatchDto?> GetImportBatchAsync(Guid id, CancellationToken ct) =>
        (await ImportBatchQuery().Where(x => x.Id == id).ToListAsync(ct)).Select(x => ToDto(x, withIssues: true)).SingleOrDefault();

    public async Task<IReadOnlyList<ImportBatchDto>> GetImportBatchesAsync(int limit, CancellationToken ct) =>
        (await ImportBatchQuery().OrderByDescending(x => x.CreatedAt).Take(limit).ToListAsync(ct)).Select(x => ToDto(x, withIssues: false)).ToList();

    private IQueryable<ImportBatch> ImportBatchQuery() => db.ImportBatches.AsNoTracking().Include(x => x.Source).Include(x => x.CreatedByUser);

    private static ImportBatchDto ToDto(ImportBatch x, bool withIssues) => new(
        x.Id, x.FileName, LeadEnum.Text(x.Status), x.SourceId, x.Source?.Name, x.SegmentId, x.EventId, x.CreatedBy, x.CreatedByUser?.DisplayName,
        x.TotalRows, x.CreatedCount, x.UpdatedCount, x.SkippedCount, x.ErrorCount, withIssues ? ImportIssuesJson.Read(x.Errors) : [], x.CreatedAt, x.UpdatedAt);

    public async Task<IReadOnlyList<PendingProjectRequest>> GetRequestsWithoutContactAsync(Guid? requestId, CancellationToken ct)
    {
        var query = db.ProjectRequests.AsNoTracking().Where(x => x.ContactId == null);
        if (requestId is { } id) query = query.Where(x => x.Id == id);
        return await query.OrderBy(x => x.CreatedAt).Select(x => new PendingProjectRequest(x.Id, x.RequestNumber, x.Name, x.Company, x.Email, x.Phone, x.City, x.CreatedAt)).ToListAsync(ct);
    }

    public Task LinkRequestAsync(Guid requestId, Guid contactId, CancellationToken ct) =>
        db.ProjectRequests.Where(x => x.Id == requestId && x.ContactId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.ContactId, contactId), ct);

    private static string DisplayName(string? first, string? last, string? email, string? phone) =>
        string.Join(' ', new[] { first, last }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } name ? name : email ?? phone ?? "Sin nombre";
}
