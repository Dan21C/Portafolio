using APX.Application.Catalog;
using APX.Application.Common;
using APX.Domain.Leads;

namespace APX.Application.Leads;

/// <summary>Casos de uso de contactos para los usuarios del CRM: consulta, alta, edición, estados e interacciones.</summary>
public sealed class ContactService(ILeadsRepository repository, LeadOptions options, TimeProvider clock)
{
    private static readonly string[] Sorts = ["newest", "oldest", "name", "score", "next_step", "last_contact"];
    private readonly LeadScoringService _scoring = new(options.ScoreWeights);

    public async Task<Result<PagedResult<ContactListItemDto>>> ListAsync(ContactQuery query, CancellationToken ct)
    {
        var errors = new FieldErrors();
        if (query.Page < 1) errors.Add("page", "Debe ser al menos 1.");
        if (query.PageSize is < 1 or > 100) errors.Add("pageSize", "Debe estar entre 1 y 100.");
        if (!Sorts.Contains(query.Sort)) errors.Add("sort", $"Usa uno de: {string.Join(", ", Sorts)}.");
        errors.Enum<LifecycleStatus>("status", query.Status);
        if (errors.Any) return Result<PagedResult<ContactListItemDto>>.Failure(errors.ToError("Consulta no válida."));
        return Result<PagedResult<ContactListItemDto>>.Success(await repository.GetContactsAsync(query, clock.GetUtcNow(), ct));
    }

    /// <summary>Regla 7: contactos activos con el próximo paso vencido, del más antiguo al más reciente.</summary>
    /// <summary>Con includeToday también trae los que vencen hoy (hasta las 23:59 en Bogotá): la vista "Mis pendientes".</summary>
    public Task<Result<PagedResult<ContactListItemDto>>> OverdueAsync(Guid? ownerId, int page, int pageSize, CancellationToken ct, bool includeToday = false) =>
        ListAsync(new ContactQuery(null, ownerId, null, null, null, null, null, true, null, "next_step", page, pageSize) { DueBy = includeToday ? EndOfTodayBogota(clock.GetUtcNow()) : null }, ct);

    private static DateTimeOffset EndOfTodayBogota(DateTimeOffset now)
    {
        var zone = ContactRules.BogotaTimeZone();
        var tomorrow = TimeZoneInfo.ConvertTime(now, zone).Date.AddDays(1);
        return new DateTimeOffset(tomorrow, zone.GetUtcOffset(tomorrow)).ToUniversalTime().AddTicks(-1);
    }

    public async Task<Result<ContactDetailDto>> ReassignAsync(Guid id, ReassignContactDto request, CancellationToken ct)
    {
        if (!LeadErrors.TryVersion(request.RowVersion, out var version)) return Result<ContactDetailDto>.Failure(Errors.Validation("Falta la versión del registro.", new Dictionary<string, string[]> { ["rowVersion"] = ["Obligatorio."] }));
        if (!await repository.ExistsAsync(LeadReference.Owner, request.OwnerId, ct)) return Result<ContactDetailDto>.Failure(Errors.Validation("Responsable no válido.", new Dictionary<string, string[]> { ["ownerId"] = ["No existe o está inactivo."] }));
        var contact = await repository.GetContactForUpdateAsync(id, ct);
        if (contact is null) return Result<ContactDetailDto>.Failure(LeadErrors.ContactNotFound);
        repository.SetExpectedVersion(contact, version);
        contact.OwnerId = request.OwnerId; contact.UpdatedAt = clock.GetUtcNow();
        return await SaveAndReturn(contact.Id, ct);
    }

    /// <summary>Regla 7: un contacto activo no se puede quedar sin próximo paso.</summary>
    public async Task<Result<ContactDetailDto>> SetNextStepAsync(Guid id, ContactNextStepDto request, CancellationToken ct)
    {
        var errors = new FieldErrors();
        if (!LeadErrors.TryVersion(request.RowVersion, out var version)) errors.Add("rowVersion", "Obligatorio.");
        var note = errors.Text("nextStepNote", request.NextStepNote, 500);
        if (errors.Any) return Result<ContactDetailDto>.Failure(errors.ToError());
        var contact = await repository.GetContactForUpdateAsync(id, ct);
        if (contact is null) return Result<ContactDetailDto>.Failure(LeadErrors.ContactNotFound);
        if (!ContactRules.RequiresNextStep(contact)) return Result<ContactDetailDto>.Failure(LeadErrors.Rule("next_step_not_applicable", "Este contacto no está en un estado activo; no lleva próximo paso."));
        if (request.NextStepAt is null) return Result<ContactDetailDto>.Failure(Errors.Validation("Un contacto activo necesita próximo paso.", new Dictionary<string, string[]> { ["nextStepAt"] = ["Obligatorio."] }));
        repository.SetExpectedVersion(contact, version);
        contact.NextStepAt = request.NextStepAt.Value.ToUniversalTime(); contact.NextStepNote = note; contact.UpdatedAt = clock.GetUtcNow();
        return await SaveAndReturn(contact.Id, ct);
    }

    public async Task<Result<ContactDetailDto>> GetAsync(Guid id, CancellationToken ct) =>
        await repository.GetContactDetailAsync(id, clock.GetUtcNow(), ct) is { } contact ? Result<ContactDetailDto>.Success(contact) : Result<ContactDetailDto>.Failure(LeadErrors.ContactNotFound);

    public async Task<Result<ContactDetailDto>> CreateAsync(ContactInput input, Actor actor, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var contact = new Contact { Id = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now, LifecycleStatus = LifecycleStatus.New };
        var applied = await ApplyInputAsync(contact, input, actor, now, ct);
        if (applied is not null) return Result<ContactDetailDto>.Failure(applied);
        contact.OwnerId ??= await repository.NextOwnerAsync(ct);
        contact.SourceId ??= await repository.SourceIdAsync(LeadSourceType.Manual, ct);
        contact.StatusHistory.Add(new ContactStatusHistory { Id = Guid.NewGuid(), ContactId = contact.Id, FromStatus = null, ToStatus = contact.LifecycleStatus, Reason = "Contacto creado", ChangedByType = actor.Type, ChangedByUserId = actor.UserId, ChangedByAgent = actor.AgentName, ChangedAt = now });
        Finish(contact, actor, now);
        repository.Add(contact);
        return await SaveAndReturn(contact.Id, ct);
    }

    public async Task<Result<ContactDetailDto>> UpdateAsync(Guid id, UpdateContactDto request, Actor actor, CancellationToken ct)
    {
        if (!LeadErrors.TryVersion(request.RowVersion, out var version)) return Result<ContactDetailDto>.Failure(Errors.Validation("Falta la versión del registro.", new Dictionary<string, string[]> { ["rowVersion"] = ["Obligatorio."] }));
        var contact = await repository.GetContactForUpdateAsync(id, ct);
        if (contact is null) return Result<ContactDetailDto>.Failure(LeadErrors.ContactNotFound);
        repository.SetExpectedVersion(contact, version);
        var now = clock.GetUtcNow();
        var applied = await ApplyInputAsync(contact, request.Contact, actor, now, ct);
        if (applied is not null) return Result<ContactDetailDto>.Failure(applied);
        contact.UpdatedAt = now;
        Finish(contact, actor, now);
        return await SaveAndReturn(contact.Id, ct);
    }

    public async Task<Result<ContactDetailDto>> ChangeStatusAsync(Guid id, ChangeContactStatusDto request, Actor actor, CancellationToken ct)
    {
        var errors = new FieldErrors();
        var status = errors.Enum<LifecycleStatus>("status", request.Status);
        if (status is null && !errors.Any) errors.Add("status", "Obligatorio.");
        if (!LeadErrors.TryVersion(request.RowVersion, out var version)) errors.Add("rowVersion", "Obligatorio.");
        var note = errors.Text("nextStepNote", request.NextStepNote, 500);
        errors.Text("reason", request.Reason, 500);
        if (errors.Any) return Result<ContactDetailDto>.Failure(errors.ToError("Cambio de estado no válido."));

        var contact = await repository.GetContactForUpdateAsync(id, ct);
        if (contact is null) return Result<ContactDetailDto>.Failure(LeadErrors.ContactNotFound);
        repository.SetExpectedVersion(contact, version);
        if (request.SequenceId is { } sequenceId)
        {
            if (status != LifecycleStatus.InSequence) return Result<ContactDetailDto>.Failure(LeadErrors.Rule("sequence_requires_in_sequence", "Solo se asigna secuencia al pasar a en secuencia."));
            if (!await repository.ExistsAsync(LeadReference.Sequence, sequenceId, ct)) return Result<ContactDetailDto>.Failure(LeadErrors.Rule("sequence_not_found", "La secuencia no existe."));
        }

        var now = clock.GetUtcNow();
        try { ContactLifecycle.ChangeStatus(contact, status!.Value, actor, now, request.Reason); }
        catch (LeadRuleException ex) { return Result<ContactDetailDto>.Failure(LeadErrors.Rule(ex)); }
        if (request.SequenceId is { } assigned) { contact.SequenceId = assigned; contact.SequenceStep = null; }
        if (ContactRules.RequiresNextStep(contact))
        {
            if (request.NextStepAt is { } next) contact.NextStepAt = next.ToUniversalTime();
            if (note is not null) contact.NextStepNote = note;
        }
        Finish(contact, actor, now);
        return await SaveAndReturn(contact.Id, ct);
    }

    /// <summary>Regla 6: registra la interacción y aplica sus efectos sobre el contacto en la misma transacción.</summary>
    public async Task<Result<InteractionResultDto>> AddInteractionAsync(Guid contactId, CreateInteractionDto request, Actor actor, CancellationToken ct) => await AddInteractionAsync(contactId, request, actor, ct, inReplyTo: null);

    private async Task<Result<InteractionResultDto>> AddInteractionAsync(Guid contactId, CreateInteractionDto request, Actor actor, CancellationToken ct, Guid? inReplyTo)
    {
        var errors = new FieldErrors();
        var channel = errors.Enum<InteractionChannel>("channel", request.Channel);
        var direction = errors.Enum<InteractionDirection>("direction", request.Direction);
        var outcome = errors.Enum<InteractionOutcome>("outcome", request.Outcome);
        if (channel is null) errors.Add("channel", "Obligatorio.");
        if (direction is null) errors.Add("direction", "Obligatorio.");
        if (outcome is null) errors.Add("outcome", "Obligatorio.");
        var subject = errors.Text("subject", request.Subject, 300);
        var content = errors.Text("content", request.Content, 20000);
        var externalId = errors.Text("externalMessageId", request.ExternalMessageId, 300);
        var note = errors.Text("nextStepNote", request.NextStepNote, 500);
        var campaign = errors.Text("campaign", request.Campaign, 200);
        var sender = Sender(errors, request.Sender, channel, direction);
        var now = clock.GetUtcNow();
        if (request.OccurredAt > now.AddMinutes(5)) errors.Add("occurredAt", "No puede estar en el futuro.");
        if (direction == InteractionDirection.Outbound && outcome is InteractionOutcome.RepliedPositive or InteractionOutcome.RepliedNeutral or InteractionOutcome.RepliedNegative or InteractionOutcome.UnsubscribeRequest)
            errors.Add("outcome", "Una respuesta o una baja deben registrarse como entrantes (inbound).");
        if (errors.Any) return Result<InteractionResultDto>.Failure(errors.ToError("Interacción no válida."));

        // Idempotencia por (canal, id externo): si ya existe, se devuelve la existente sin repetir efectos.
        if (externalId is not null && await repository.FindInteractionAsync(channel!.Value, externalId, ct) is { } existing)
            return await ExistingInteraction(existing, contactId, ct);

        var contact = await repository.GetContactForUpdateAsync(contactId, ct);
        if (contact is null) return Result<InteractionResultDto>.Failure(LeadErrors.ContactNotFound);
        if (direction == InteractionDirection.Outbound && ContactRules.IsBlocked(contact))
            return Result<InteractionResultDto>.Failure(LeadErrors.Rule("contact_blocked", "El contacto pidió no ser contactado; no se pueden registrar contactos salientes."));
        if (request.OpportunityId is { } opportunityId && !await repository.ExistsAsync(LeadReference.Opportunity, opportunityId, ct))
            return Result<InteractionResultDto>.Failure(LeadErrors.Rule("opportunity_not_found", "La oportunidad no existe."));
        if (request.EventId is { } eventId && !await repository.ExistsAsync(LeadReference.Event, eventId, ct))
            return Result<InteractionResultDto>.Failure(Errors.Validation("Interacción no válida.", new Dictionary<string, string[]> { ["eventId"] = ["No existe."] }));
        var occurredAt = (request.OccurredAt ?? now).ToUniversalTime();
        if (IsCampaignEmail(channel!.Value, direction!.Value, campaign) && !request.AllowDuplicate
            && (await repository.LastCampaignEmailsAsync([contact.Id], campaign!, occurredAt - EmailLogRules.DuplicateWindow, occurredAt + EmailLogRules.DuplicateWindow, ct)).TryGetValue(contact.Id, out var previous))
            return Result<InteractionResultDto>.Failure(DuplicateCampaign(campaign!, previous));

        var interaction = new Interaction
        {
            Id = Guid.NewGuid(), ContactId = contact.Id, OpportunityId = request.OpportunityId, UserId = actor.UserId,
            Channel = channel!.Value, Direction = direction!.Value, Outcome = outcome!.Value, Subject = subject, Content = content,
            OccurredAt = occurredAt, ExternalMessageId = externalId, CreatedByType = actor.Type, CreatedByAgent = actor.AgentName, CreatedAt = now, UpdatedAt = now,
            Campaign = campaign, Sender = sender, InReplyToId = inReplyTo, EventId = request.EventId ?? (channel == InteractionChannel.Email ? contact.EventId : null),
        };
        repository.Add(interaction);
        contact.Interactions.Add(interaction);
        var meetingBooked = ContactRules.ApplyInteraction(contact, interaction, actor, now);
        Guid? opportunityCreated = null;
        if (meetingBooked && !await repository.HasOpenOpportunityAsync(contact.Id, ct))
        {
            var opportunity = new Opportunity
            {
                Id = Guid.NewGuid(), ContactId = contact.Id, CompanyId = contact.CompanyId, OwnerId = contact.OwnerId, EventId = contact.EventId,
                Title = $"Reunión con {contact.Company?.Name ?? contact.DisplayName}", Stage = OpportunityStage.Meeting, CreatedAt = now, UpdatedAt = now,
            };
            repository.Add(opportunity);
            interaction.OpportunityId ??= opportunity.Id;
            opportunityCreated = opportunity.Id;
        }
        if (ContactRules.RequiresNextStep(contact))
        {
            if (request.NextStepAt is { } next) contact.NextStepAt = next.ToUniversalTime();
            if (note is not null) contact.NextStepNote = note;
        }
        Finish(contact, actor, now);

        var saved = await repository.SaveAsync(ct);
        if (saved == SaveStatus.DuplicateExternalMessage && externalId is not null)
        {
            repository.Reset();
            if (await repository.FindInteractionAsync(channel.Value, externalId, ct) is { } raced) return await ExistingInteraction(raced, contactId, ct);
        }
        if (saved != SaveStatus.Saved) return Result<InteractionResultDto>.Failure(LeadErrors.FromSave(saved));
        var dto = await repository.GetInteractionAsync(interaction.Id, ct);
        var detail = await repository.GetContactDetailAsync(contact.Id, clock.GetUtcNow(), ct);
        return Result<InteractionResultDto>.Success(new(dto!, true, opportunityCreated, detail!));
    }

    /// <summary>
    /// Registro masivo de un correo enviado. Cada contacto queda creado, omitido (duplicado de campaña, bloqueado o sin correo)
    /// o con error (no existe). Los creados se guardan en una sola transacción: si falla, no se guarda ninguno.
    /// </summary>
    public async Task<Result<BulkEmailResultDto>> BulkRegisterEmailsAsync(BulkSentEmailDto request, Actor actor, CancellationToken ct)
    {
        const int max = 200;
        var errors = new FieldErrors();
        var ids = (request.ContactIds ?? []).Distinct().ToList();
        if (ids.Count == 0) errors.Add("contactIds", "Elige al menos un contacto.");
        if (ids.Count > max) errors.Add("contactIds", $"Máximo {max} contactos por registro.");
        var email = request.Email;
        if (email is null) errors.Add("email", "Obligatorio.");
        var subject = errors.Text("email.subject", email?.Subject, 300, required: true);
        var campaign = errors.Text("email.campaign", email?.Campaign, 200);
        var content = errors.Text("email.notes", email?.Notes, 20000);
        var sender = Sender(errors, email?.Sender, InteractionChannel.Email, InteractionDirection.Outbound);
        var now = clock.GetUtcNow();
        if (email?.SentAt > now.AddMinutes(5)) errors.Add("email.sentAt", "No puede estar en el futuro.");
        if (email?.EventId is { } eventId && !await repository.ExistsAsync(LeadReference.Event, eventId, ct)) errors.Add("email.eventId", "No existe.");
        if (errors.Any) return Result<BulkEmailResultDto>.Failure(errors.ToError("Registro masivo no válido."));

        var sentAt = (email!.SentAt ?? now).ToUniversalTime();
        var contacts = (await repository.GetContactsForUpdateAsync(ids, ct)).ToDictionary(x => x.Id);
        var previous = campaign is null || email.AllowDuplicate ? new Dictionary<Guid, DateTimeOffset>()
            : await repository.LastCampaignEmailsAsync(contacts.Keys, campaign, sentAt - EmailLogRules.DuplicateWindow, sentAt + EmailLogRules.DuplicateWindow, ct);

        var items = new List<BulkEmailItemDto>();
        var created = new List<(Guid ContactId, Interaction Interaction)>();
        foreach (var id in ids)
        {
            if (!contacts.TryGetValue(id, out var contact)) { items.Add(new(id, "error", "contact_not_found", "El contacto no existe.", null)); continue; }
            if (ContactRules.IsBlocked(contact)) { items.Add(new(id, "skipped", "contact_blocked", "Pidió no ser contactado.", null)); continue; }
            if (contact.Email is null) { items.Add(new(id, "skipped", "no_email", "No tiene correo.", null)); continue; }
            if (contact.EmailStatus == EmailStatus.Invalid) { items.Add(new(id, "skipped", "email_invalid", "Su correo es inválido.", null)); continue; }
            if (previous.TryGetValue(id, out var last)) { items.Add(new(id, "skipped", "duplicate_campaign_email", DuplicateCampaign(campaign!, last).Detail, null)); continue; }

            var interaction = new Interaction
            {
                Id = Guid.NewGuid(), ContactId = id, UserId = actor.UserId, Channel = InteractionChannel.Email, Direction = InteractionDirection.Outbound, Outcome = InteractionOutcome.Sent,
                Subject = subject, Content = content, OccurredAt = sentAt, Campaign = campaign, Sender = sender, EventId = email.EventId ?? contact.EventId,
                CreatedByType = actor.Type, CreatedByAgent = actor.AgentName, CreatedAt = now, UpdatedAt = now,
            };
            repository.Add(interaction);
            contact.Interactions.Add(interaction);
            ContactRules.ApplyInteraction(contact, interaction, actor, now);
            Finish(contact, actor, now);
            created.Add((id, interaction));
        }

        if (created.Count > 0)
        {
            var saved = await repository.SaveAsync(ct);
            if (saved != SaveStatus.Saved)
            {
                repository.Reset();
                var reason = LeadErrors.FromSave(saved).Detail;
                var failed = created.Select(x => x.ContactId).ToHashSet();
                items = items.Where(x => !failed.Contains(x.ContactId)).Concat(created.Select(x => new BulkEmailItemDto(x.ContactId, "error", "not_saved", $"No se guardó ninguno: {reason}", null))).ToList();
                created.Clear();
            }
            else items.AddRange(created.Select(x => new BulkEmailItemDto(x.ContactId, "created", null, null, x.Interaction.Id)));
        }
        var ordered = ids.Select(id => items.First(x => x.ContactId == id)).ToList();
        return Result<BulkEmailResultDto>.Success(new(ordered.Count(x => x.Result == "created"), ordered.Count(x => x.Result == "skipped"), ordered.Count(x => x.Result == "error"), ordered));
    }

    /// <summary>Marca la respuesta a un correo saliente: crea la interacción entrante enlazada y el contacto pasa a respondió.</summary>
    public async Task<Result<InteractionResultDto>> MarkReplyAsync(Guid contactId, Guid interactionId, MarkReplyDto request, Actor actor, CancellationToken ct)
    {
        var errors = new FieldErrors();
        var outcome = errors.Enum<InteractionOutcome>("outcome", request.Outcome);
        if (outcome is null && !errors.Any) errors.Add("outcome", "Obligatorio.");
        else if (outcome is { } value && !EmailLogRules.ReplyOutcomes.Contains(value)) errors.Add("outcome", "Usa una respuesta: positiva, neutral, negativa, reunión agendada o pidió la baja.");
        if (request.RepliedAt > clock.GetUtcNow().AddMinutes(5)) errors.Add("repliedAt", "No puede estar en el futuro.");
        if (errors.Any) return Result<InteractionResultDto>.Failure(errors.ToError("Respuesta no válida."));

        var found = await repository.GetInteractionWithReplyAsync(interactionId, ct);
        if (found is not { } original || original.Interaction.ContactId != contactId) return Result<InteractionResultDto>.Failure(Errors.NotFound("interaction_not_found", "El correo no existe en este contacto."));
        if (original.Interaction is not { Channel: InteractionChannel.Email, Direction: InteractionDirection.Outbound })
            return Result<InteractionResultDto>.Failure(LeadErrors.Rule("not_an_outbound_email", "Solo se puede marcar la respuesta de un correo enviado."));
        if (original.ReplyId is not null) return Result<InteractionResultDto>.Failure(Errors.Conflict("reply_exists", "Ese correo ya tiene una respuesta registrada."));
        var repliedAt = (request.RepliedAt ?? clock.GetUtcNow()).ToUniversalTime();
        if (repliedAt < original.Interaction.OccurredAt) return Result<InteractionResultDto>.Failure(Errors.Validation("Respuesta no válida.", new Dictionary<string, string[]> { ["repliedAt"] = ["No puede ser anterior al envío del correo."] }));

        var subject = original.Interaction.Subject is { } s ? (s.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? s : $"Re: {s}") : null;
        var result = await AddInteractionAsync(contactId, new CreateInteractionDto("email", "inbound", LeadEnum.Text(outcome!.Value), subject?[..Math.Min(subject.Length, 300)], request.Content, repliedAt, null, null, request.NextStepAt, request.NextStepNote,
            original.Interaction.Campaign, original.Interaction.EventId), actor, ct, inReplyTo: interactionId);
        return result;
    }

    private static bool IsCampaignEmail(InteractionChannel channel, InteractionDirection direction, string? campaign) =>
        channel == InteractionChannel.Email && direction == InteractionDirection.Outbound && campaign is not null;

    private static AppError DuplicateCampaign(string campaign, DateTimeOffset previous) =>
        Errors.Conflict("duplicate_campaign_email", $"Este contacto ya tiene un correo de la campaña \"{campaign}\" del {TimeZoneInfo.ConvertTime(previous, ContactRules.BogotaTimeZone()):dd/MM/yyyy HH:mm}; espera 72 horas entre envíos.");

    /// <summary>Remitente de un correo saliente: el indicado o el configurado. En otros canales se ignora.</summary>
    private string? Sender(FieldErrors errors, string? value, InteractionChannel? channel, InteractionDirection? direction)
    {
        if (channel != InteractionChannel.Email || direction != InteractionDirection.Outbound) return null;
        var text = errors.Text("sender", value, 320);
        if (text is null) return options.DefaultSender;
        var normalized = Normalize.Email(text);
        if (normalized is null) errors.Add("sender", "Correo no válido.");
        return normalized;
    }

    public async Task<Result> DeleteAsync(Guid id, string? rowVersion, CancellationToken ct)
    {
        var contact = await repository.GetContactForUpdateAsync(id, ct);
        if (contact is null) return Result.Failure(LeadErrors.ContactNotFound);
        if (LeadErrors.TryVersion(rowVersion, out var version)) repository.SetExpectedVersion(contact, version);
        var now = clock.GetUtcNow();
        contact.DeletedAt = now; contact.UpdatedAt = now;
        var saved = await repository.SaveAsync(ct);
        return saved == SaveStatus.Saved ? Result.Success() : Result.Failure(LeadErrors.FromSave(saved));
    }

    private async Task<Result<InteractionResultDto>> ExistingInteraction(Interaction existing, Guid contactId, CancellationToken ct)
    {
        if (existing.ContactId != contactId) return Result<InteractionResultDto>.Failure(Errors.Conflict("interaction_exists", "Ese id externo ya está registrado en otro contacto."));
        var dto = await repository.GetInteractionAsync(existing.Id, ct);
        var detail = await repository.GetContactDetailAsync(contactId, clock.GetUtcNow(), ct);
        return Result<InteractionResultDto>.Success(new(dto!, false, null, detail!));
    }

    /// <summary>Reglas que se aplican después de cualquier cambio: calidad del correo, próximo paso por defecto y lead score.</summary>
    internal void Finish(Contact contact, Actor actor, DateTimeOffset now)
    {
        ContactRules.ApplyEmailQuality(contact, actor, now);
        if (ContactRules.RequiresNextStep(contact) && contact.NextStepAt is null) contact.NextStepAt = ContactRules.DefaultNextStep(now);
        contact.LeadScore = _scoring.Calculate(contact, contact.Company, LeadInterest.From(contact.Interactions));
    }

    private async Task<Result<ContactDetailDto>> SaveAndReturn(Guid id, CancellationToken ct)
    {
        var saved = await repository.SaveAsync(ct);
        if (saved != SaveStatus.Saved) return Result<ContactDetailDto>.Failure(LeadErrors.FromSave(saved));
        return Result<ContactDetailDto>.Success((await repository.GetContactDetailAsync(id, clock.GetUtcNow(), ct))!);
    }

    /// <summary>Aplica los campos editables, resuelve la empresa y valida. Devuelve el error o null si todo está bien.</summary>
    private async Task<AppError?> ApplyInputAsync(Contact contact, ContactInput input, Actor actor, DateTimeOffset now, CancellationToken ct)
    {
        var e = new FieldErrors();
        var firstName = e.Text("firstName", input.FirstName, 120);
        var lastName = e.Text("lastName", input.LastName, 120);
        var jobTitle = e.Text("jobTitle", input.JobTitle, 200);
        var department = e.Enum<Department>("department", input.Department);
        var seniority = e.Enum<Seniority>("seniority", input.Seniority);
        var decisionRole = e.Enum<DecisionRole>("decisionRole", input.DecisionRole);
        var rawEmail = e.Text("email", input.Email, 320);
        var email = Normalize.Email(rawEmail);
        if (rawEmail is not null && email is null) e.Add("email", "Correo no válido.");
        var emailStatus = e.Enum<EmailStatus>("emailStatus", input.EmailStatus);
        if (input.HunterConfidence is < 0 or > 100) e.Add("hunterConfidence", "Debe estar entre 0 y 100.");
        var rawPhone = e.Text("phone", input.Phone, 50);
        var phone = Normalize.Phone(rawPhone, options.DefaultPhoneCountryCode);
        if (rawPhone is not null && phone is null) e.Add("phone", "Teléfono no válido.");
        var linkedin = e.Text("linkedinUrl", input.LinkedinUrl, 500);
        var consent = e.Enum<ConsentStatus>("consentStatus", input.ConsentStatus);
        var consentSource = e.Text("consentSource", input.ConsentSource, 200);
        var companyName = e.Text("companyName", input.CompanyName, 200);
        var rawDomain = e.Text("companyDomain", input.CompanyDomain, 255);
        var companyDomain = Normalize.Domain(rawDomain);
        if (rawDomain is not null && companyDomain is null) e.Add("companyDomain", "Dominio no válido.");
        var utm = (Source: e.Text("utmSource", input.UtmSource, 200), Medium: e.Text("utmMedium", input.UtmMedium, 200), Campaign: e.Text("utmCampaign", input.UtmCampaign, 200), Content: e.Text("utmContent", input.UtmContent, 200), Term: e.Text("utmTerm", input.UtmTerm, 200));
        var nextStepNote = e.Text("nextStepNote", input.NextStepNote, 500);
        var notes = e.Text("notes", input.Notes, 10000);
        var tags = (input.Tags ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (tags.Any(x => x.Length > 60)) e.Add("tags", "Cada etiqueta tiene máximo 60 caracteres.");
        if (input.WhatsappOptIn && !input.HasWhatsapp) e.Add("whatsappOptIn", "Solo aplica si el contacto tiene WhatsApp.");
        if (consent == ConsentStatus.OptedIn && ContactRules.IsBlocked(contact)) e.Add("consentStatus", "El contacto pidió no ser contactado; no se puede marcar como autorizado.");
        if (e.Any) return e.ToError();

        foreach (var (reference, id, field) in new[] { (LeadReference.Source, input.SourceId, "sourceId"), (LeadReference.Segment, input.SegmentId, "segmentId"), (LeadReference.Event, input.EventId, "eventId"), (LeadReference.Owner, input.OwnerId, "ownerId") })
            if (id is { } value && !await repository.ExistsAsync(reference, value, ct)) e.Add(field, "No existe.");
        if (email is not null && await repository.EmailInUseAsync(email, contact.Id, ct)) return Errors.Conflict("contact_email_exists", "Ya existe un contacto con ese correo.");

        // Empresa: por id, o por dominio (deduplicación); si no existe y hay nombre o dominio, se crea.
        Company? company = null;
        if (input.CompanyId is { } companyId)
        {
            company = await repository.GetCompanyForUpdateAsync(companyId, ct);
            if (company is null) e.Add("companyId", "No existe.");
        }
        else if (companyName is not null || companyDomain is not null)
        {
            var domain = companyDomain ?? FreeMailDomains.CompanyDomainFromEmail(email);
            company = domain is null ? null : await repository.FindCompanyByDomainAsync(domain, ct);
            if (company is null)
            {
                company = new Company { Id = Guid.NewGuid(), Name = companyName ?? domain!, Domain = domain, CreatedAt = now, UpdatedAt = now };
                repository.Add(company);
            }
        }
        if (e.Any) return e.ToError();

        var wasBlocked = ContactRules.IsBlocked(contact);
        contact.FirstName = firstName; contact.LastName = lastName; contact.JobTitle = jobTitle; contact.Department = department;
        contact.Seniority = seniority ?? Seniority.Unknown; contact.DecisionRole = decisionRole ?? DecisionRole.Unknown;
        if (contact.Email != email && emailStatus is null) contact.EmailStatus = EmailStatus.NotVerified;
        contact.Email = email;
        if (emailStatus is { } status) contact.EmailStatus = status;
        contact.HunterConfidence = input.HunterConfidence;
        contact.Phone = phone; contact.HasWhatsapp = input.HasWhatsapp && phone is not null;
        if (input.WhatsappOptIn && !contact.WhatsappOptIn) contact.WhatsappOptInAt = now;
        contact.WhatsappOptIn = input.WhatsappOptIn && contact.HasWhatsapp && !wasBlocked;
        if (!contact.WhatsappOptIn) contact.WhatsappOptInAt = null;
        contact.LinkedinUrl = linkedin;
        contact.Company = company; contact.CompanyId = company?.Id;
        // Regla 3: el consentimiento retirado no se puede revertir editando el contacto.
        if (consent is { } newConsent && !wasBlocked && newConsent != contact.ConsentStatus)
        {
            contact.ConsentStatus = newConsent; contact.ConsentAt = now; contact.ConsentSource = consentSource ?? (actor.Type == ActorType.User ? "crm" : actor.AgentName);
            if (newConsent == ConsentStatus.OptedOut)
            {
                contact.WhatsappOptIn = false; contact.WhatsappOptInAt = null;
                if (contact.LifecycleStatus != LifecycleStatus.DoNotContact) ContactLifecycle.ChangeStatus(contact, LifecycleStatus.DoNotContact, actor, now, "Retiró el consentimiento");
            }
        }
        if (input.MarketingConsent is { } marketing && marketing != contact.MarketingConsent)
        {
            if (marketing && ContactRules.IsBlocked(contact)) return Errors.Validation("El contacto pidió no ser contactado.", new Dictionary<string, string[]> { ["marketingConsent"] = ["No se puede marcar en un contacto bloqueado."] });
            contact.MarketingConsent = marketing; contact.MarketingConsentAt = marketing ? now : null;
        }
        if (contact.ConsentStatus == ConsentStatus.OptedOut) { contact.MarketingConsent = false; contact.MarketingConsentAt = null; }
        contact.SourceId = input.SourceId ?? contact.SourceId; contact.SegmentId = input.SegmentId; contact.EventId = input.EventId;
        if (input.OwnerId is not null) contact.OwnerId = input.OwnerId;
        contact.UtmSource = utm.Source; contact.UtmMedium = utm.Medium; contact.UtmCampaign = utm.Campaign; contact.UtmContent = utm.Content; contact.UtmTerm = utm.Term;
        if (ContactRules.RequiresNextStep(contact)) { contact.NextStepAt = input.NextStepAt?.ToUniversalTime() ?? contact.NextStepAt; contact.NextStepNote = nextStepNote; }
        contact.Tags = tags; contact.Notes = notes;

        e.AddRange(ContactRules.ValidateIdentity(contact));
        return e.Any ? e.ToError() : null;
    }
}
