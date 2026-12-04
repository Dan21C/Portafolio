using System.Text.Json;
using APX.Application.Common;
using APX.Domain.Leads;

namespace APX.Application.Leads.Import;

/// <summary>
/// Importación del CSV de Hunter: previsualización con el mapeo detectado y confirmación. Aplica la deduplicación de la
/// regla 2 (contacto por correo, empresa por dominio, solo se llenan campos vacíos) y el bloqueo de la regla 3.
/// Procesa por lotes de <see cref="HunterImportOptions.BatchSize"/> filas, cada lote en una transacción; si un lote
/// falla, se reprocesa fila por fila para que un error solo afecte a su fila.
/// </summary>
public sealed class HunterImportService(ILeadsRepository repository, ContactService contacts, LeadOptions leadOptions, HunterImportOptions options, TimeProvider clock)
{
    public const string Skipped = "skipped";
    public const string Error = "error";
    public const string Warning = "warning";
    /// <summary>Discard reason de los contactos que llegan descartados desde la Hoja APX.</summary>
    public const string SheetDiscardReason = "Importado de hoja";

    public Result<ImportPreviewDto> Preview(string fileName, byte[] content, IReadOnlyDictionary<string, string?>? mapping, string? profile = null)
    {
        var parsed = Parse(fileName, content, mapping, profile);
        if (!parsed.Succeeded) return Result<ImportPreviewDto>.Failure(parsed.Error!);
        var (table, columns, chosen, ignored) = parsed.Value!;

        var warnings = new List<string>();
        if (!columns.Has(ImportField.Email)) warnings.Add("No se encontró la columna del correo: elige cuál es antes de importar.");
        if (!columns.Has(ImportField.FirstName) && !columns.Has(ImportField.FullName) && !columns.Has(ImportField.CompanyName))
            warnings.Add("No hay columna de nombre ni de empresa: los contactos necesitan al menos uno de los dos.");
        if (table.Rows.Count > options.MaxRows) warnings.Add($"El archivo tiene {table.Rows.Count} filas; el máximo por importación es {options.MaxRows}.");

        var mapped = columns.ToDto();
        var used = mapped.Values.Where(x => x is not null).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows = table.Rows.Take(options.PreviewRows).Select(row => new ImportPreviewRowDto(
            row.Number,
            Enum.GetValues<ImportField>().Where(columns.Has).ToDictionary(LeadEnum.Text, field => columns.Get(row, field)),
            Read(row, columns, chosen).Issues)).ToList();
        if (ignored > 0) warnings.Add($"Se ignora{(ignored == 1 ? "" : "n")} {ignored} fila{(ignored == 1 ? "" : "s")} de ejemplo.");
        return Result<ImportPreviewDto>.Success(new(
            fileName, LeadEnum.Text(chosen), ignored, table.Rows.Count, table.Delimiter == '\t' ? "tab" : table.Delimiter.ToString(), table.Headers, mapped,
            table.Headers.Where(h => h.Length > 0 && !used.Contains(h)).ToList(), LeadEnum.Names<ImportField>(), rows, warnings, options.MaxRows));
    }

    public async Task<Result<ImportBatchDto>> ConfirmAsync(HunterImportRequest request, Actor actor, CancellationToken ct)
    {
        var parsed = Parse(request.FileName, request.Content, request.Mapping, request.Profile);
        if (!parsed.Succeeded) return Result<ImportBatchDto>.Failure(parsed.Error!);
        var (table, columns, profile, _) = parsed.Value!;

        var errors = new FieldErrors();
        if (!columns.Has(ImportField.Email)) errors.Add("mapping.email", "Elige la columna del correo: es la clave para no duplicar contactos.");
        if (table.Rows.Count == 0) errors.Add("file", "El archivo no tiene filas de datos.");
        if (table.Rows.Count > options.MaxRows) errors.Add("file", $"Máximo {options.MaxRows} filas por importación; divide el archivo.");
        var consent = errors.Enum<ConsentStatus>("consentStatus", request.ConsentStatus) ?? ConsentStatus.Unknown;
        if (consent is not (ConsentStatus.Unknown or ConsentStatus.LegitimateInterest)) errors.Add("consentStatus", "En una importación solo se admite unknown o legitimate_interest.");
        var sourceId = request.SourceId ?? await repository.SourceIdAsync(LeadSourceType.Hunter, ct);
        if (sourceId is null) errors.Add("sourceId", "Obligatorio: no hay una fuente de tipo Hunter configurada.");
        else if (!await repository.ExistsAsync(LeadReference.Source, sourceId.Value, ct)) errors.Add("sourceId", "No existe.");
        if (request.SegmentId is { } segment && !await repository.ExistsAsync(LeadReference.Segment, segment, ct)) errors.Add("segmentId", "No existe.");
        if (request.EventId is { } leadEvent && !await repository.ExistsAsync(LeadReference.Event, leadEvent, ct)) errors.Add("eventId", "No existe.");
        if (errors.Any) return Result<ImportBatchDto>.Failure(errors.ToError("No se puede importar el archivo."));

        var now = clock.GetUtcNow();
        var batch = new ImportBatch
        {
            Id = Guid.NewGuid(), SourceId = sourceId!.Value, FileName = request.FileName, Status = ImportBatchStatus.Processing, TotalRows = table.Rows.Count,
            CreatedBy = actor.UserId, SegmentId = request.SegmentId, EventId = request.EventId, CreatedAt = now, UpdatedAt = now,
        };
        await repository.AddImportBatchAsync(batch, ct);

        var run = new ImportRun(batch, consent, await repository.OwnerRotationAsync(ct), profile) { Email = row => columns.Get(row, ImportField.Email) };
        try
        {
            foreach (var chunk in table.Rows.Chunk(Math.Max(1, options.BatchSize))) await ProcessChunkAsync(chunk, columns, run, actor, ct);
            await repository.CompleteImportBatchAsync(batch.Id, ImportBatchStatus.Completed, run.Counts(table.Rows.Count), ImportIssuesJson.Write(run.Issues), clock.GetUtcNow(), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            repository.Reset();
            run.Issues.Add(new(0, null, Error, $"La importación se detuvo: {ex.Message}"));
            await repository.CompleteImportBatchAsync(batch.Id, ImportBatchStatus.Failed, run.Counts(table.Rows.Count), ImportIssuesJson.Write(run.Issues), clock.GetUtcNow(), CancellationToken.None);
        }
        return Result<ImportBatchDto>.Success((await repository.GetImportBatchAsync(batch.Id, ct))!);
    }

    public async Task<Result<ImportBatchDto>> GetAsync(Guid id, CancellationToken ct) =>
        await repository.GetImportBatchAsync(id, ct) is { } batch ? Result<ImportBatchDto>.Success(batch) : Result<ImportBatchDto>.Failure(Errors.NotFound("import_not_found", "La importación no existe."));

    public Task<IReadOnlyList<ImportBatchDto>> ListAsync(CancellationToken ct) => repository.GetImportBatchesAsync(50, ct);

    /// <summary>CSV con las filas omitidas y con error, para corregir y volver a importar.</summary>
    public async Task<Result<string>> ErrorsCsvAsync(Guid id, CancellationToken ct)
    {
        var batch = await repository.GetImportBatchAsync(id, ct);
        if (batch is null) return Result<string>.Failure(Errors.NotFound("import_not_found", "La importación no existe."));
        return Result<string>.Success(CsvWriter.Write(["fila", "correo", "resultado", "motivo"],
            batch.Issues.Select(x => (IReadOnlyList<string?>)[x.Row.ToString(), x.Email, x.Result switch { Error => "error", Warning => "aviso", _ => "omitida" }, x.Reason])));
    }

    // Procesamiento

    private async Task ProcessChunkAsync(CsvRow[] chunk, ColumnMapping columns, ImportRun run, Actor actor, CancellationToken ct)
    {
        var ownerCursor = run.OwnerCursor;
        var outcomes = new List<(CsvRow Row, RowOutcome Outcome)>();
        var chunkFailed = false;
        try
        {
            foreach (var row in chunk) outcomes.Add((row, await ProcessRowAsync(row, columns, run, actor, ct)));
            chunkFailed = await repository.SaveAsync(ct) != SaveStatus.Saved;
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { chunkFailed = true; }
        repository.Reset(); run.ClearChunk();

        if (!chunkFailed) { foreach (var (row, outcome) in outcomes) run.Record(row, outcome); return; }

        // Algo del lote no se pudo guardar: se repite fila por fila para aislar el error.
        run.OwnerCursor = ownerCursor;
        foreach (var row in chunk)
        {
            RowOutcome outcome;
            try
            {
                outcome = await ProcessRowAsync(row, columns, run, actor, ct);
                if (outcome.Kind is RowKind.Created or RowKind.Updated or RowKind.Unchanged)
                {
                    var saved = await repository.SaveAsync(ct);
                    if (saved != SaveStatus.Saved) outcome = RowOutcome.Failed(SaveMessage(saved));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { outcome = RowOutcome.Failed($"Error inesperado: {ex.Message}"); }
            repository.Reset(); run.ClearChunk();
            run.Record(row, outcome);
        }
    }

    private async Task<RowOutcome> ProcessRowAsync(CsvRow row, ColumnMapping columns, ImportRun run, Actor actor, CancellationToken ct)
    {
        var data = Read(row, columns, run.Profile);
        if (data.Email is null) return RowOutcome.Failed(data.Issues.FirstOrDefault(x => x.Contains("correo", StringComparison.OrdinalIgnoreCase)) ?? "Sin correo.");
        var now = clock.GetUtcNow();
        var repeatedFrom = run.FirstRowOf(data.Email, row.Number);

        var contact = run.ChunkContacts.GetValueOrDefault(data.Email) ?? await repository.FindContactByEmailAsync(data.Email, ct);
        if (contact is not null && ContactRules.IsBlocked(contact))
            return RowOutcome.Skip(contact.LifecycleStatus == LifecycleStatus.DoNotContact ? "Contacto bloqueado (do_not_contact): no se reimporta." : "Contacto bloqueado (retiró el consentimiento): no se reimporta.");

        var created = contact is null;
        var changed = false;
        var company = contact?.Company ?? await CompanyAsync(data, run, now, ct);
        if (company is not null && !run.CreatedCompanies.Contains(company.Id)) changed |= FillCompany(company, data, now);

        var warnings = new List<string>();
        Guid? eventId = null;
        if (data.EventName is not null)
        {
            var key = Normalize.Name(data.EventName);
            if (!run.EventIds.TryGetValue(key, out eventId)) run.EventIds[key] = eventId = await repository.FindEventIdByNameAsync(key, ct);
            if (eventId is null) warnings.Add($"No existe el evento \"{data.EventName}\": la fila se importó sin evento.");
        }
        eventId ??= run.Batch.EventId;

        if (contact is null)
        {
            if (data.FirstName is null && data.LastName is null && company is null) return RowOutcome.Failed("La fila necesita un nombre o una empresa.");
            // El estado de la hoja solo aplica al crear: en un contacto existente manda el CRM.
            var status = data.Status ?? LifecycleStatus.New;
            contact = new Contact
            {
                Id = Guid.NewGuid(), Email = data.Email, Company = company, CompanyId = company?.Id, LifecycleStatus = status,
                DiscardReason = status == LifecycleStatus.Discarded ? SheetDiscardReason : null, Notes = data.Notes,
                ConsentStatus = run.Consent, ConsentAt = run.Consent == ConsentStatus.Unknown ? null : now, ConsentSource = run.Consent == ConsentStatus.Unknown ? null : $"import:{run.Batch.Id}",
                SourceId = run.Batch.SourceId, SegmentId = run.Batch.SegmentId, EventId = eventId, OwnerId = run.NextOwner(),
                CreatedAt = now, UpdatedAt = now,
            };
            FillContact(contact, data);
            contact.StatusHistory.Add(new ContactStatusHistory { Id = Guid.NewGuid(), ContactId = contact.Id, ToStatus = status, Reason = status == LifecycleStatus.Discarded ? $"{SheetDiscardReason}: {run.Batch.FileName} (fila {row.Number})" : $"Importado de {run.Batch.FileName} (fila {row.Number})", ChangedByType = actor.Type, ChangedByUserId = actor.UserId, ChangedByAgent = actor.AgentName, ChangedAt = now });
            repository.Add(contact);
        }
        else
        {
            changed |= FillContact(contact, data);
            if (contact.CompanyId is null && company is not null) { contact.Company = company; contact.CompanyId = company.Id; changed = true; }
            if (contact.SegmentId is null && run.Batch.SegmentId is not null) { contact.SegmentId = run.Batch.SegmentId; changed = true; }
            if (contact.EventId is null && eventId is not null) { contact.EventId = eventId; changed = true; }
            changed |= Fill(contact.Notes, data.Notes, v => contact.Notes = v);
            if (contact.ConsentStatus == ConsentStatus.Unknown && run.Consent == ConsentStatus.LegitimateInterest) { contact.ConsentStatus = run.Consent; contact.ConsentAt = now; contact.ConsentSource = $"import:{run.Batch.Id}"; changed = true; }
            if (contact.OwnerId is null && run.NextOwner() is { } owner) { contact.OwnerId = owner; changed = true; }
            if (changed) contact.UpdatedAt = now;
        }

        if (ContactRules.ValidateIdentity(contact) is { Count: > 0 } invalid) return RowOutcome.Failed(invalid.Values.First()[0]);
        contacts.Finish(contact, actor, now);
        run.ChunkContacts[data.Email] = contact;
        if (created) return RowOutcome.Create() with { Warnings = warnings };
        if (changed) return RowOutcome.Update() with { Warnings = warnings };
        return RowOutcome.Unchanged(repeatedFrom is { } first ? $"Correo repetido en el archivo (fila {first}), sin datos nuevos." : "Ya existía, sin datos nuevos.") with { Warnings = warnings };
    }

    private async Task<Company?> CompanyAsync(RowData data, ImportRun run, DateTimeOffset now, CancellationToken ct)
    {
        var domain = data.Domain ?? FreeMailDomains.CompanyDomainFromEmail(data.Email);
        if (domain is not null)
        {
            if (run.ChunkCompanies.TryGetValue(domain, out var cached)) return cached;
            var existing = await repository.FindCompanyByDomainAsync(domain, ct);
            if (existing is not null) return run.ChunkCompanies[domain] = existing;
        }
        else if (data.CompanyName is not null)
        {
            // Sin dominio no hay deduplicación por regla 2; dentro de la misma importación se reutiliza por nombre.
            var key = $"name:{data.CompanyName.ToLowerInvariant()}";
            if (run.ChunkCompanies.TryGetValue(key, out var cached)) return cached;
            if (run.CompaniesByName.TryGetValue(key, out var id) && await repository.GetCompanyForUpdateAsync(id, ct) is { } known) return run.ChunkCompanies[key] = known;
        }
        else return null;

        var company = new Company { Id = Guid.NewGuid(), Name = data.CompanyName ?? domain!, Domain = domain, CreatedAt = now, UpdatedAt = now };
        FillCompany(company, data, now);
        repository.Add(company);
        run.CreatedCompanies.Add(company.Id);
        var cacheKey = domain ?? $"name:{data.CompanyName!.ToLowerInvariant()}";
        run.ChunkCompanies[cacheKey] = company;
        if (domain is null) run.CompaniesByName[cacheKey] = company.Id;
        return company;
    }

    private static bool FillCompany(Company company, RowData data, DateTimeOffset now)
    {
        var changed = false;
        changed |= Fill(company.Domain, data.Domain, v => company.Domain = v);
        changed |= Fill(company.City, data.City, v => company.City = v);
        changed |= Fill(company.Country, data.Country, v => company.Country = v);
        changed |= Fill(company.Website, data.Website, v => company.Website = v);
        if (company.Industry is null && data.Industry is not null) { company.Industry = data.Industry; changed = true; }
        if (company.SizeRange is null && data.SizeRange is not null) { company.SizeRange = data.SizeRange; changed = true; }
        if (changed) company.UpdatedAt = now;
        return changed;
    }

    private static bool FillContact(Contact contact, RowData data)
    {
        var changed = false;
        changed |= Fill(contact.FirstName, data.FirstName, v => contact.FirstName = v);
        changed |= Fill(contact.LastName, data.LastName, v => contact.LastName = v);
        changed |= Fill(contact.JobTitle, data.JobTitle, v => contact.JobTitle = v);
        changed |= Fill(contact.Phone, data.Phone, v => contact.Phone = v);
        changed |= Fill(contact.LinkedinUrl, data.LinkedinUrl, v => contact.LinkedinUrl = v);
        if (contact.Department is null && data.Department is not null) { contact.Department = data.Department; changed = true; }
        if (contact.Seniority == Seniority.Unknown && data.Seniority is not null) { contact.Seniority = data.Seniority.Value; changed = true; }
        if (contact.HunterConfidence is null && data.Confidence is not null) { contact.HunterConfidence = data.Confidence; changed = true; }
        // "Vacío" para el estado del correo es not_verified: una verificación de Hunter no pisa una hecha a mano o por rebote.
        if (contact.EmailStatus == EmailStatus.NotVerified && data.EmailStatus is { } status && status != EmailStatus.NotVerified) { contact.EmailStatus = status; changed = true; }
        return changed;
    }

    // Lectura y validación de la fila (se comparte con la previsualización)

    private sealed record RowData(
        string? Email, string? FirstName, string? LastName, string? JobTitle, Department? Department, Seniority? Seniority, string? LinkedinUrl, string? Phone,
        int? Confidence, EmailStatus? EmailStatus, string? CompanyName, string? Domain, Industry? Industry, CompanySizeRange? SizeRange,
        string? City, string? Country, string? Website, IReadOnlyList<string> Issues)
    {
        public LifecycleStatus? Status { get; init; }
        public string? EventName { get; init; }
        public string? Notes { get; init; }
    }

    private RowData Read(CsvRow row, ColumnMapping columns, ImportProfile profile)
    {
        var issues = new List<string>();
        string? Text(ImportField field, int max) => columns.Get(row, field) is { } v ? (v.Length > max ? v[..max] : v) : null;

        var rawEmail = columns.Get(row, ImportField.Email);
        var email = Normalize.Email(rawEmail);
        if (rawEmail is null) issues.Add("Sin correo.");
        else if (email is null) issues.Add($"Correo no válido: {rawEmail}.");

        var first = Text(ImportField.FirstName, 120); var last = Text(ImportField.LastName, 120);
        if (first is null && last is null && columns.Get(row, ImportField.FullName) is { } full)
            (first, last) = profile == ImportProfile.ApxSheet ? SplitFirstWord(full) : ContactIntakeService.SplitName(full);
        var (city, country) = (Text(ImportField.City, 120), Text(ImportField.Country, 120));
        if (columns.Get(row, ImportField.CityCountry) is { } place)
        {
            var parts = place.Split(',', 2, StringSplitOptions.TrimEntries);
            city ??= parts[0] is { Length: > 0 } c ? Cut(c, 120) : null;
            country ??= parts.Length > 1 && parts[1].Length > 0 ? Cut(parts[1], 120) : null;
        }
        var rawLeadStatus = columns.Get(row, ImportField.LeadStatus);
        var leadStatus = HunterValues.LeadStatus(rawLeadStatus);
        if (rawLeadStatus is not null && leadStatus is null) issues.Add($"Estado no reconocido, queda new: {rawLeadStatus}.");
        var noteLines = new[] { columns.Get(row, ImportField.Notes), columns.Get(row, ImportField.Origin) is { } origin ? $"Origen: {origin}" : null, columns.Get(row, ImportField.RegisteredAt) is { } date ? $"Fecha de registro: {date}" : null }
            .Where(x => x is not null).ToList();

        var rawPhone = columns.Get(row, ImportField.Phone);
        var phone = Normalize.Phone(rawPhone, leadOptions.DefaultPhoneCountryCode);
        if (rawPhone is not null && phone is null) issues.Add($"Teléfono no válido, se omite: {rawPhone}.");

        var rawDomain = columns.Get(row, ImportField.Domain);
        var domain = Normalize.Domain(rawDomain);
        if (rawDomain is not null && domain is null) issues.Add($"Dominio no válido, se omite: {rawDomain}.");
        if (domain is not null && FreeMailDomains.Contains(domain)) domain = null;

        var rawConfidence = columns.Get(row, ImportField.Confidence);
        var confidence = HunterValues.Confidence(rawConfidence);
        if (rawConfidence is not null && confidence is null) issues.Add($"Confianza no reconocida, se omite: {rawConfidence}.");
        var rawStatus = columns.Get(row, ImportField.VerificationStatus);
        var status = HunterValues.EmailStatus(rawStatus);
        if (rawStatus is not null && status is null) issues.Add($"Estado de verificación no reconocido, queda not_verified: {rawStatus}.");
        var rawSeniority = columns.Get(row, ImportField.Seniority);
        var seniority = HunterValues.Seniority(rawSeniority);
        if (rawSeniority is not null && seniority is null) issues.Add($"Seniority no reconocido, se omite: {rawSeniority}.");
        var rawSize = columns.Get(row, ImportField.CompanySize);
        var size = HunterValues.CompanySize(rawSize);
        if (rawSize is not null && size is null) issues.Add($"Tamaño de empresa no reconocido, se omite: {rawSize}.");

        return new(email, first, last, Text(ImportField.JobTitle, 200), HunterValues.Department(columns.Get(row, ImportField.Department)), seniority,
            Text(ImportField.LinkedinUrl, 500), phone, confidence, status, Text(ImportField.CompanyName, 200), domain,
            HunterValues.Industry(columns.Get(row, ImportField.Industry), options), size, city, country, Text(ImportField.Website, 500), issues)
        { Status = leadStatus, EventName = Text(ImportField.EventName, 300), Notes = noteLines.Count == 0 ? null : Cut(string.Join('\n', noteLines), 4000) };
    }

    private static string Cut(string value, int max) => value.Length > max ? value[..max] : value;

    /// <summary>Hoja APX: la primera palabra es el nombre y el resto el apellido.</summary>
    public static (string? First, string? Last) SplitFirstWord(string name)
    {
        var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch { 0 => (null, null), 1 => (Cut(parts[0], 120), null), _ => (Cut(parts[0], 120), Cut(parts[1].Trim(), 120)) };
    }

    private sealed record ParsedFile(CsvTable Table, ColumnMapping Columns, ImportProfile Profile, int IgnoredRows);

    private Result<ParsedFile> Parse(string fileName, byte[] content, IReadOnlyDictionary<string, string?>? mapping, string? profileName)
    {
        ImportProfile? requested = null;
        if (!string.IsNullOrWhiteSpace(profileName))
        {
            if (!LeadEnum.TryParse<ImportProfile>(profileName, out var p)) return Result<ParsedFile>.Failure(Errors.Validation("Perfil de importación no válido.", new Dictionary<string, string[]> { ["profile"] = [$"Usa uno de: {string.Join(", ", LeadEnum.Names<ImportProfile>())}."] }));
            requested = p;
        }
        var parsed = ParseTable(fileName, content, mapping, requested);
        if (!parsed.Succeeded) return Result<ParsedFile>.Failure(parsed.Error!);
        var (table, columns, profile) = parsed.Value!;
        // La plantilla trae una fila de ejemplo marcada en Notas: no se importa ni cuenta.
        var rows = table.Rows.Where(r => !(columns.Get(r, ImportField.Notes)?.StartsWith("FILA DE EJEMPLO", StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        return Result<ParsedFile>.Success(new(new CsvTable { Headers = table.Headers, Rows = rows, Delimiter = table.Delimiter }, columns, profile, table.Rows.Count - rows.Count));
    }

    private Result<(CsvTable Table, ColumnMapping Columns, ImportProfile Profile)> ParseTable(string fileName, byte[] content, IReadOnlyDictionary<string, string?>? mapping, ImportProfile? requested)
    {
        if (content.Length == 0) return Result<(CsvTable, ColumnMapping, ImportProfile)>.Failure(FileError("El archivo está vacío."));
        if (content.Length > options.MaxFileBytes) return Result<(CsvTable, ColumnMapping, ImportProfile)>.Failure(FileError($"El archivo supera el máximo de {options.MaxFileBytes / 1024 / 1024} MB."));
        if (!fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) && !fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) return Result<(CsvTable, ColumnMapping, ImportProfile)>.Failure(FileError("Sube un archivo .csv."));
        CsvTable table;
        try { table = CsvTable.Parse(content); }
        catch (CsvFormatException ex) { return Result<(CsvTable, ColumnMapping, ImportProfile)>.Failure(FileError(ex.Message)); }
        var profile = requested ?? HunterImportOptions.DetectProfile(table);
        if (mapping is null || mapping.Count == 0) return Result<(CsvTable, ColumnMapping, ImportProfile)>.Success((table, ColumnMapping.Detect(table, options, profile), profile));
        var columns = ColumnMapping.FromUser(table, mapping, out var errors);
        return errors.Count > 0 ? Result<(CsvTable, ColumnMapping, ImportProfile)>.Failure(Errors.Validation("El mapeo de columnas no es válido.", errors.ToDictionary(x => x.Key, x => x.Value))) : Result<(CsvTable, ColumnMapping, ImportProfile)>.Success((table, columns, profile));
    }

    private static AppError FileError(string message) => Errors.Validation(message, new Dictionary<string, string[]> { ["file"] = [message] });

    private static string SaveMessage(SaveStatus status) => status switch
    {
        SaveStatus.DuplicateEmail => "Otro proceso creó un contacto con este correo al mismo tiempo; vuelve a importar la fila.",
        SaveStatus.DuplicateDomain => "Otro proceso creó la empresa con este dominio al mismo tiempo; vuelve a importar la fila.",
        SaveStatus.Concurrency => "El contacto cambió mientras se importaba; vuelve a importar la fila.",
        _ => "La base de datos rechazó la fila (dato fuera de rango o referencia inválida).",
    };

    private static bool Fill(string? current, string? incoming, Action<string> set)
    {
        if (!string.IsNullOrWhiteSpace(current) || string.IsNullOrWhiteSpace(incoming)) return false;
        set(incoming); return true;
    }

    // Estado de una importación en curso

    private enum RowKind { Created, Updated, Unchanged, Skipped, Failed }

    private sealed record RowOutcome(RowKind Kind, string? Reason)
    {
        public IReadOnlyList<string> Warnings { get; init; } = [];
        public static RowOutcome Create() => new(RowKind.Created, null);
        public static RowOutcome Update() => new(RowKind.Updated, null);
        public static RowOutcome Unchanged(string reason) => new(RowKind.Unchanged, reason);
        public static RowOutcome Skip(string reason) => new(RowKind.Skipped, reason);
        public static RowOutcome Failed(string reason) => new(RowKind.Failed, reason);
    }

    private sealed class ImportRun(ImportBatch batch, ConsentStatus consent, IReadOnlyList<Guid> owners, ImportProfile profile)
    {
        public ImportProfile Profile { get; } = profile;
        public Dictionary<string, Guid?> EventIds { get; } = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _firstRowByEmail = new(StringComparer.OrdinalIgnoreCase);
        private int _created, _updated, _skipped, _errors;
        public ImportBatch Batch { get; } = batch;
        public ConsentStatus Consent { get; } = consent;
        public int OwnerCursor { get; set; }
        public List<ImportRowIssue> Issues { get; } = [];
        public Dictionary<string, Contact> ChunkContacts { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Company> ChunkCompanies { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Guid> CompaniesByName { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<Guid> CreatedCompanies { get; } = [];

        public Guid? NextOwner() => owners.Count == 0 ? null : owners[OwnerCursor++ % owners.Count];

        /// <summary>Fila donde apareció antes el mismo correo, o null si es la primera vez.</summary>
        public int? FirstRowOf(string email, int row) => _firstRowByEmail.TryAdd(email, row) || _firstRowByEmail[email] == row ? null : _firstRowByEmail[email];

        public void ClearChunk() { ChunkContacts.Clear(); ChunkCompanies.Clear(); CreatedCompanies.Clear(); }

        public void Record(CsvRow row, RowOutcome outcome)
        {
            if (outcome.Kind is not RowKind.Failed) foreach (var warning in outcome.Warnings) Issues.Add(new(row.Number, Email(row), Warning, warning));
            switch (outcome.Kind)
            {
                case RowKind.Created: _created++; break;
                case RowKind.Updated: _updated++; break;
                case RowKind.Unchanged or RowKind.Skipped: _skipped++; Issues.Add(new(row.Number, Email(row), Skipped, outcome.Reason!)); break;
                default: _errors++; Issues.Add(new(row.Number, Email(row), Error, outcome.Reason!)); break;
            }
        }

        // El correo tal como vino, para que el usuario reconozca la fila en el reporte.
        public Func<CsvRow, string?> Email { get; set; } = _ => null;

        public ImportCounts Counts(int total) => new(total, _created, _updated, _skipped, _errors);
    }
}

/// <summary>Formato del detalle por fila guardado en import_batches.errors (jsonb).</summary>
public static class ImportIssuesJson
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static string Write(IReadOnlyList<ImportRowIssue> issues) => JsonSerializer.Serialize(issues, Json);
    public static IReadOnlyList<ImportRowIssue> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<ImportRowIssue>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }
}
