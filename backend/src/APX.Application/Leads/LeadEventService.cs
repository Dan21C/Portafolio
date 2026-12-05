using APX.Application.Catalog;
using APX.Application.Common;
using APX.Domain.Leads;

namespace APX.Application.Leads;

/// <summary>Casos de uso de sedes y eventos del CRM.</summary>
public sealed class LeadEventService(ILeadEventsRepository repository, TimeProvider clock)
{
    private static AppError VenueNotFound => Errors.NotFound("venue_not_found", "La sede no existe.");
    private static AppError EventNotFound => Errors.NotFound("event_not_found", "El evento no existe.");
    private static AppError MissingVersion => Errors.Validation("Falta la versión del registro.", new Dictionary<string, string[]> { ["rowVersion"] = ["Obligatorio."] });

    // ---------- Sedes ----------

    public async Task<Result<PagedResult<VenueDto>>> ListVenuesAsync(VenueQuery query, CancellationToken ct)
    {
        var e = new FieldErrors();
        Paging(e, query.Page, query.PageSize);
        if (e.Any) return Result<PagedResult<VenueDto>>.Failure(e.ToError("Consulta no válida."));
        return Result<PagedResult<VenueDto>>.Success(await repository.GetVenuesAsync(query, ct));
    }

    public async Task<Result<VenueDto>> GetVenueAsync(Guid id, CancellationToken ct) =>
        await repository.GetVenueAsync(id, ct) is { } venue ? Result<VenueDto>.Success(venue) : Result<VenueDto>.Failure(VenueNotFound);

    public async Task<Result<VenueDto>> CreateVenueAsync(VenueInput input, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var venue = new Venue { Id = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now };
        if (await ApplyAsync(venue, input, ct) is { } error) return Result<VenueDto>.Failure(error);
        repository.Add(venue);
        return await SaveVenue(venue.Id, ct);
    }

    public async Task<Result<VenueDto>> UpdateVenueAsync(Guid id, UpdateVenueDto request, CancellationToken ct)
    {
        if (!LeadErrors.TryVersion(request.RowVersion, out var version)) return Result<VenueDto>.Failure(MissingVersion);
        var venue = await repository.GetVenueForUpdateAsync(id, ct);
        if (venue is null) return Result<VenueDto>.Failure(VenueNotFound);
        repository.SetExpectedVersion(venue, version);
        if (await ApplyAsync(venue, request.Venue, ct) is { } error) return Result<VenueDto>.Failure(error);
        venue.UpdatedAt = clock.GetUtcNow();
        return await SaveVenue(venue.Id, ct);
    }

    /// <summary>Borrado físico, bloqueado si algún evento usa la sede.</summary>
    public async Task<Result> DeleteVenueAsync(Guid id, string? rowVersion, CancellationToken ct)
    {
        var venue = await repository.GetVenueForUpdateAsync(id, ct);
        if (venue is null) return Result.Failure(VenueNotFound);
        var events = await repository.VenueEventCountAsync(id, ct);
        if (events > 0) return Result.Failure(Errors.Conflict("venue_in_use", $"No se puede borrar la sede: la usa{(events == 1 ? " 1 evento" : $"n {events} eventos")}. Cambia la sede de esos eventos primero."));
        if (LeadErrors.TryVersion(rowVersion, out var version)) repository.SetExpectedVersion(venue, version);
        repository.Remove(venue);
        var saved = await repository.SaveAsync(ct);
        return saved == SaveStatus.Saved ? Result.Success() : Result.Failure(FromSave(saved));
    }

    private async Task<AppError?> ApplyAsync(Venue venue, VenueInput input, CancellationToken ct)
    {
        var e = new FieldErrors();
        var name = e.Text("name", input.Name, 250, required: true);
        var city = e.Text("city", input.City, 120);
        var country = e.Text("country", input.Country, 80);
        var address = e.Text("address", input.Address, 300);
        var website = Url(e, "website", input.Website);
        var notes = e.Text("notes", input.Notes, 4000);
        if (input.Capacity is <= 0) e.Add("capacity", "Debe ser mayor que cero.");
        if (e.Any) return e.ToError();
        var normalized = Normalize.Name(name!);
        if (await repository.VenueNameInUseAsync(normalized, city, venue.Id, ct)) return Errors.Conflict("venue_exists", "Ya existe una sede con ese nombre en esa ciudad.");
        venue.Name = name!; venue.NormalizedName = normalized; venue.City = city; venue.Country = country; venue.Address = address;
        venue.Capacity = input.Capacity; venue.Website = website; venue.Notes = notes;
        return null;
    }

    private async Task<Result<VenueDto>> SaveVenue(Guid id, CancellationToken ct)
    {
        var saved = await repository.SaveAsync(ct);
        return saved == SaveStatus.Saved ? Result<VenueDto>.Success((await repository.GetVenueAsync(id, ct))!) : Result<VenueDto>.Failure(FromSave(saved));
    }

    // ---------- Eventos ----------

    public async Task<Result<PagedResult<EventListItemDto>>> ListEventsAsync(EventQuery query, CancellationToken ct)
    {
        var e = new FieldErrors();
        Paging(e, query.Page, query.PageSize);
        e.Enum<EventStatus>("status", query.Status);
        if (!EventRules.DatesAreValid(query.From, query.To)) e.Add("to", "Debe ser igual o posterior a la fecha inicial.");
        if (e.Any) return Result<PagedResult<EventListItemDto>>.Failure(e.ToError("Consulta no válida."));
        return Result<PagedResult<EventListItemDto>>.Success(await repository.GetEventsAsync(query, ct));
    }

    public async Task<Result<EventDetailDto>> GetEventAsync(Guid id, CancellationToken ct) =>
        await repository.GetEventAsync(id, ct) is { } leadEvent ? Result<EventDetailDto>.Success(leadEvent) : Result<EventDetailDto>.Failure(EventNotFound);

    public async Task<Result<EventDetailDto>> CreateEventAsync(EventInput input, Actor actor, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var leadEvent = new LeadEvent { Id = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now, CreatedByType = actor.Type, CreatedByAgent = actor.AgentName };
        if (await ApplyAsync(leadEvent, input, ct) is { } error) return Result<EventDetailDto>.Failure(error);
        repository.Add(leadEvent);
        return await SaveEvent(leadEvent.Id, ct);
    }

    public async Task<Result<EventDetailDto>> UpdateEventAsync(Guid id, UpdateEventDto request, CancellationToken ct)
    {
        if (!LeadErrors.TryVersion(request.RowVersion, out var version)) return Result<EventDetailDto>.Failure(MissingVersion);
        var leadEvent = await repository.GetEventForUpdateAsync(id, ct);
        if (leadEvent is null) return Result<EventDetailDto>.Failure(EventNotFound);
        repository.SetExpectedVersion(leadEvent, version);
        if (await ApplyAsync(leadEvent, request.Event, ct) is { } error) return Result<EventDetailDto>.Failure(error);
        leadEvent.UpdatedAt = clock.GetUtcNow();
        return await SaveEvent(leadEvent.Id, ct);
    }

    /// <summary>Borrado lógico, bloqueado si el evento tiene contactos, oportunidades o lotes de importación.</summary>
    public async Task<Result> DeleteEventAsync(Guid id, string? rowVersion, CancellationToken ct)
    {
        var leadEvent = await repository.GetEventForUpdateAsync(id, ct);
        if (leadEvent is null) return Result.Failure(EventNotFound);
        var usage = await repository.GetEventUsageAsync(id, ct);
        if (usage.InUse) return Result.Failure(Errors.Conflict("event_in_use", $"No se puede borrar el evento: tiene {Describe(usage)}. Puedes marcarlo como descartado."));
        if (LeadErrors.TryVersion(rowVersion, out var version)) repository.SetExpectedVersion(leadEvent, version);
        var now = clock.GetUtcNow(); leadEvent.DeletedAt = now; leadEvent.UpdatedAt = now;
        var saved = await repository.SaveAsync(ct);
        return saved == SaveStatus.Saved ? Result.Success() : Result.Failure(FromSave(saved));
    }

    private static string Describe(EventUsage usage)
    {
        var parts = new List<string>();
        if (usage.Contacts > 0) parts.Add(usage.Contacts == 1 ? "1 contacto" : $"{usage.Contacts} contactos");
        if (usage.Opportunities > 0) parts.Add(usage.Opportunities == 1 ? "1 oportunidad" : $"{usage.Opportunities} oportunidades");
        if (usage.ImportBatches > 0) parts.Add(usage.ImportBatches == 1 ? "1 lote de importación" : $"{usage.ImportBatches} lotes de importación");
        return parts.Count == 1 ? parts[0] : string.Join(", ", parts[..^1]) + " y " + parts[^1];
    }

    private async Task<AppError?> ApplyAsync(LeadEvent leadEvent, EventInput input, CancellationToken ct)
    {
        var e = new FieldErrors();
        var name = e.Text("name", input.Name, 250, required: true);
        if (input.Edition is < 1900 or > 2200) e.Add("edition", "Escribe el año de la edición (por ejemplo 2027).");
        var city = e.Text("city", input.City, 120);
        var country = e.Text("country", input.Country, 80);
        var website = Url(e, "website", input.Website);
        var notes = e.Text("notes", input.Notes, 4000);
        var impact = e.Enum<EventImpact>("impact", input.Impact);
        var status = e.Enum<EventStatus>("status", input.Status);
        if (input.EstimatedAttendees is < 0) e.Add("estimatedAttendees", "No puede ser negativo.");
        if (!EventRules.DatesAreValid(input.StartDate, input.EndDate)) e.Add("endDate", "La fecha de fin debe ser igual o posterior a la de inicio.");
        var sectors = new List<string>();
        foreach (var sector in (input.Sectors ?? []).Where(x => !string.IsNullOrWhiteSpace(x)))
            if (LeadEnum.TryParse<Industry>(sector, out var industry)) { var text = LeadEnum.Text(industry); if (!sectors.Contains(text)) sectors.Add(text); }
            else e.Add("sectors", $"Sector no válido: {sector}. Usa uno de: {string.Join(", ", LeadEnum.Names<Industry>())}.");
        Venue? venue = null;
        if (input.VenueId is { } venueId && (venue = await repository.GetVenueForUpdateAsync(venueId, ct)) is null) e.Add("venueId", "No existe.");
        if (e.Any) return e.ToError();

        var normalized = Normalize.Name(name!);
        if (await repository.EventInUseByNameAsync(normalized, input.Edition, leadEvent.Id, ct))
            return Errors.Conflict("event_exists", $"Ya existe el evento \"{EventRules.DisplayName(name!, input.Edition)}\".");

        leadEvent.Name = name!; leadEvent.NormalizedName = normalized; leadEvent.Edition = input.Edition;
        leadEvent.VenueId = venue?.Id;
        // Si no se escribe ciudad o país, se toman de la sede.
        leadEvent.City = city ?? venue?.City; leadEvent.Country = country ?? venue?.Country;
        leadEvent.StartDate = input.StartDate; leadEvent.EndDate = input.EndDate; leadEvent.Sectors = sectors;
        leadEvent.EstimatedAttendees = input.EstimatedAttendees; leadEvent.Impact = impact; leadEvent.Website = website; leadEvent.Notes = notes;
        if (status is { } newStatus) leadEvent.Status = newStatus;
        return null;
    }

    private async Task<Result<EventDetailDto>> SaveEvent(Guid id, CancellationToken ct)
    {
        var saved = await repository.SaveAsync(ct);
        return saved == SaveStatus.Saved ? Result<EventDetailDto>.Success((await repository.GetEventAsync(id, ct))!) : Result<EventDetailDto>.Failure(FromSave(saved));
    }

    // ---------- Comunes ----------

    private static void Paging(FieldErrors e, int page, int pageSize)
    {
        if (page < 1) e.Add("page", "Debe ser al menos 1.");
        if (pageSize is < 1 or > 100) e.Add("pageSize", "Debe estar entre 1 y 100.");
    }

    private static string? Url(FieldErrors e, string field, string? value)
    {
        var text = e.Text(field, value, 500);
        if (text is null) return null;
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !uri.Host.Contains('.')) { e.Add(field, "Dirección web no válida."); return null; }
        return text;
    }

    /// <summary>Los índices únicos se revisan antes de guardar; aquí se cubre la carrera entre dos sesiones.</summary>
    private static AppError FromSave(SaveStatus status) => status switch
    {
        SaveStatus.Concurrency => LeadErrors.Concurrency,
        SaveStatus.DuplicateVenue => Errors.Conflict("venue_exists", "Ya existe una sede con ese nombre en esa ciudad."),
        SaveStatus.DuplicateEvent => Errors.Conflict("event_exists", "Ya existe un evento con ese nombre y edición."),
        _ => LeadErrors.FromSave(status),
    };
}
