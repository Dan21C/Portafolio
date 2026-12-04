using APX.Domain.Leads;

namespace APX.Application.Leads;

/// <summary>
/// Alta de contactos desde fuentes automáticas con la deduplicación de la regla 2: el contacto es único por correo y la
/// empresa por dominio; si ya existe, solo se llenan los campos vacíos y nunca se pisa lo editado a mano. Un contacto
/// bloqueado (regla 3) no cambia de estado aunque vuelva a llegar.
/// </summary>
public sealed class ContactIntakeService(ILeadsRepository repository, ContactService contacts, LeadOptions options, TimeProvider clock)
{
    public Task<IntakeResult?> UpsertAsync(ContactIntake intake, LeadSourceType sourceType, Actor actor, CancellationToken ct) => UpsertAsync(intake, sourceType, actor, retry: true, ct);

    private async Task<IntakeResult?> UpsertAsync(ContactIntake intake, LeadSourceType sourceType, Actor actor, bool retry, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var email = Normalize.Email(intake.Email);
        var phone = Normalize.Phone(intake.Phone, options.DefaultPhoneCountryCode);
        if (email is null && phone is null) return null;
        var firstName = Clean(intake.FirstName, 120); var lastName = Clean(intake.LastName, 120);
        var domain = Normalize.Domain(intake.CompanyDomain) ?? FreeMailDomains.CompanyDomainFromEmail(email);
        var companyName = Clean(intake.CompanyName, 200);

        var contact = email is null ? null : await repository.FindContactByEmailAsync(email, ct);
        var created = contact is null;
        var changed = false;
        var companyCreated = false;

        Company? company = contact?.Company;
        if (company is null && (domain is not null || companyName is not null))
        {
            company = domain is null ? null : await repository.FindCompanyByDomainAsync(domain, ct);
            if (company is null && (companyName is not null || domain is not null))
            {
                company = new Company { Id = Guid.NewGuid(), Name = companyName ?? domain!, Domain = domain, City = Clean(intake.City, 120), CreatedAt = now, UpdatedAt = now };
                repository.Add(company);
                companyCreated = true;
            }
        }
        else if (company is not null)
        {
            changed |= Fill(company.City, Clean(intake.City, 120), v => company.City = v);
            changed |= Fill(company.Domain, domain, v => company.Domain = v);
        }

        if (contact is null)
        {
            contact = new Contact
            {
                Id = Guid.NewGuid(), FirstName = firstName, LastName = lastName, Email = email, Phone = phone, JobTitle = Clean(intake.JobTitle, 200),
                Company = company, CompanyId = company?.Id, LifecycleStatus = LifecycleStatus.New,
                ConsentStatus = ConsentStatus.OptedIn, ConsentAt = now, ConsentSource = intake.ConsentSource,
                MarketingConsent = intake.MarketingConsent, MarketingConsentAt = intake.MarketingConsent ? now : null,
                SourceId = await repository.SourceIdAsync(sourceType, ct), OwnerId = await repository.NextOwnerAsync(ct),
                NextStepAt = now, NextStepNote = Clean(intake.NextStepNote, 500), CreatedAt = now, UpdatedAt = now,
            };
            contact.StatusHistory.Add(new ContactStatusHistory { Id = Guid.NewGuid(), ContactId = contact.Id, ToStatus = LifecycleStatus.New, Reason = $"Creado desde {LeadEnum.Text(sourceType)}", ChangedByType = actor.Type, ChangedByUserId = actor.UserId, ChangedByAgent = actor.AgentName, ChangedAt = now });
            repository.Add(contact);
        }
        else
        {
            changed |= Fill(contact.FirstName, firstName, v => contact.FirstName = v);
            changed |= Fill(contact.LastName, lastName, v => contact.LastName = v);
            changed |= Fill(contact.Phone, phone, v => contact.Phone = v);
            changed |= Fill(contact.JobTitle, Clean(intake.JobTitle, 200), v => contact.JobTitle = v);
            if (contact.CompanyId is null && company is not null) { contact.Company = company; contact.CompanyId = company.Id; changed = true; }
            // Pidió algo por el formulario: queda autorizado, salvo que haya retirado el consentimiento (regla 3).
            if (contact.ConsentStatus is ConsentStatus.Unknown or ConsentStatus.LegitimateInterest) { contact.ConsentStatus = ConsentStatus.OptedIn; contact.ConsentAt = now; contact.ConsentSource = intake.ConsentSource; changed = true; }
            if (intake.MarketingConsent && !contact.MarketingConsent && !ContactRules.IsBlocked(contact)) { contact.MarketingConsent = true; contact.MarketingConsentAt = now; changed = true; }
            if (contact.OwnerId is null) { contact.OwnerId = await repository.NextOwnerAsync(ct); changed = true; }
            if (ContactRules.RequiresNextStep(contact) && contact.NextStepAt is null) { contact.NextStepAt = now; contact.NextStepNote ??= Clean(intake.NextStepNote, 500); changed = true; }
            if (changed) contact.UpdatedAt = now;
        }

        contacts.Finish(contact, actor, now);
        var saved = await repository.SaveAsync(ct);
        if (retry && saved is SaveStatus.DuplicateEmail or SaveStatus.DuplicateDomain)
        {
            // Otro proceso creó el contacto o la empresa al mismo tiempo: se reintenta una vez ya con el registro existente.
            repository.Reset();
            return await UpsertAsync(intake, sourceType, actor, retry: false, ct);
        }
        if (saved != SaveStatus.Saved) throw new InvalidOperationException($"No se pudo guardar el contacto: {saved}.");
        return new(contact.Id, created ? IntakeOutcome.Created : changed ? IntakeOutcome.Updated : IntakeOutcome.Unchanged, companyCreated);
    }

    /// <summary>Crea o asocia el contacto de una solicitud del formulario web y lo enlaza a la solicitud.</summary>
    public async Task<Guid?> LinkProjectRequestAsync(Guid requestId, CancellationToken ct)
    {
        var request = (await repository.GetRequestsWithoutContactAsync(requestId, ct)).SingleOrDefault();
        if (request is null) return null;
        var result = await UpsertAsync(ToIntake(request), LeadSourceType.WebForm, Actor.System, ct);
        if (result is null) return null;
        await repository.LinkRequestAsync(request.Id, result.ContactId, ct);
        return result.ContactId;
    }

    /// <summary>Backfill de las solicitudes existentes sin contacto. Con dryRun solo informa qué haría, sin escribir nada.</summary>
    public async Task<BackfillReport> BackfillProjectRequestsAsync(bool dryRun, CancellationToken ct)
    {
        var pending = await repository.GetRequestsWithoutContactAsync(null, ct);
        var items = new List<BackfillItem>(); int created = 0, linked = 0, failed = 0;
        var seenInRun = new Dictionary<string, Guid?>(StringComparer.OrdinalIgnoreCase);
        foreach (var request in pending.OrderBy(x => x.CreatedAt))
        {
            var email = Normalize.Email(request.Email);
            if (dryRun)
            {
                var existing = email is null ? null : await repository.FindContactByEmailAsync(email, ct);
                var willCreate = existing is null && (email is null || !seenInRun.ContainsKey(email));
                if (email is not null) seenInRun.TryAdd(email, existing?.Id);
                if (willCreate) created++; else linked++;
                items.Add(new(request.RequestNumber, request.Email, willCreate ? "crearía contacto" : "asociaría a contacto existente", existing?.Id));
                repository.Reset();
                continue;
            }
            try
            {
                var result = await UpsertAsync(ToIntake(request), LeadSourceType.WebForm, Actor.System, ct);
                if (result is null) { failed++; items.Add(new(request.RequestNumber, request.Email, "omitida: sin correo ni teléfono válidos", null)); continue; }
                await repository.LinkRequestAsync(request.Id, result.ContactId, ct);
                if (result.Outcome == IntakeOutcome.Created) created++; else linked++;
                items.Add(new(request.RequestNumber, request.Email, result.Outcome == IntakeOutcome.Created ? "contacto creado" : "asociada a contacto existente", result.ContactId));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                repository.Reset(); failed++;
                items.Add(new(request.RequestNumber, request.Email, $"error: {ex.Message}", null));
            }
        }
        return new(dryRun, pending.Count, created, linked, failed, items);
    }

    private static ContactIntake ToIntake(PendingProjectRequest request)
    {
        var (first, last) = SplitName(request.Name);
        return new(first, last, request.Email, request.Phone, request.Company, null, request.City, null, $"web_form:{request.RequestNumber}", $"Atender solicitud {request.RequestNumber}");
    }

    public static (string? First, string? Last) SplitName(string? name)
    {
        var parts = (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch { 0 => (null, null), 1 => (parts[0], null), 2 => (parts[0], parts[1]), 3 => (parts[0], $"{parts[1]} {parts[2]}"), _ => ($"{parts[0]} {parts[1]}", string.Join(' ', parts[2..])) };
    }

    private static string? Clean(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var t && t.Length > max ? t[..max] : value.Trim();

    /// <summary>Solo llena si el campo está vacío.</summary>
    private static bool Fill(string? current, string? incoming, Action<string> set)
    {
        if (!string.IsNullOrWhiteSpace(current) || string.IsNullOrWhiteSpace(incoming)) return false;
        set(incoming); return true;
    }
}
