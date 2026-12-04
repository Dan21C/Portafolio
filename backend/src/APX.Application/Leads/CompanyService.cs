using APX.Application.Catalog;
using APX.Application.Common;
using APX.Domain.Leads;

namespace APX.Application.Leads;

public sealed class CompanyService(ILeadsRepository repository, TimeProvider clock)
{
    private static readonly string[] Sorts = ["name", "newest", "oldest"];

    public async Task<Result<PagedResult<CompanyListItemDto>>> ListAsync(CompanyQuery query, CancellationToken ct)
    {
        var e = new FieldErrors();
        if (query.Page < 1) e.Add("page", "Debe ser al menos 1.");
        if (query.PageSize is < 1 or > 100) e.Add("pageSize", "Debe estar entre 1 y 100.");
        if (!Sorts.Contains(query.Sort)) e.Add("sort", $"Usa uno de: {string.Join(", ", Sorts)}.");
        e.Enum<Industry>("industry", query.Industry); e.Enum<IcpFit>("icpFit", query.IcpFit);
        if (e.Any) return Result<PagedResult<CompanyListItemDto>>.Failure(e.ToError("Consulta no válida."));
        return Result<PagedResult<CompanyListItemDto>>.Success(await repository.GetCompaniesAsync(query, ct));
    }

    public async Task<Result<CompanyDetailDto>> GetAsync(Guid id, CancellationToken ct) =>
        await repository.GetCompanyDetailAsync(id, ct) is { } company ? Result<CompanyDetailDto>.Success(company) : Result<CompanyDetailDto>.Failure(LeadErrors.CompanyNotFound);

    public async Task<Result<CompanyDetailDto>> CreateAsync(CompanyInput input, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var company = new Company { Id = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now };
        if (await ApplyAsync(company, input, ct) is { } error) return Result<CompanyDetailDto>.Failure(error);
        repository.Add(company);
        return await SaveAndReturn(company.Id, ct);
    }

    public async Task<Result<CompanyDetailDto>> UpdateAsync(Guid id, UpdateCompanyDto request, CancellationToken ct)
    {
        if (!LeadErrors.TryVersion(request.RowVersion, out var version)) return Result<CompanyDetailDto>.Failure(Errors.Validation("Falta la versión del registro.", new Dictionary<string, string[]> { ["rowVersion"] = ["Obligatorio."] }));
        var company = await repository.GetCompanyForUpdateAsync(id, ct);
        if (company is null) return Result<CompanyDetailDto>.Failure(LeadErrors.CompanyNotFound);
        repository.SetExpectedVersion(company, version);
        if (await ApplyAsync(company, request.Company, ct) is { } error) return Result<CompanyDetailDto>.Failure(error);
        company.UpdatedAt = clock.GetUtcNow();
        return await SaveAndReturn(company.Id, ct);
    }

    /// <summary>Borrado lógico. Los contactos conservan el vínculo (la empresa deja de aparecer en listas).</summary>
    public async Task<Result> DeleteAsync(Guid id, string? rowVersion, CancellationToken ct)
    {
        var company = await repository.GetCompanyForUpdateAsync(id, ct);
        if (company is null) return Result.Failure(LeadErrors.CompanyNotFound);
        if (LeadErrors.TryVersion(rowVersion, out var version)) repository.SetExpectedVersion(company, version);
        var now = clock.GetUtcNow(); company.DeletedAt = now; company.UpdatedAt = now;
        var saved = await repository.SaveAsync(ct);
        return saved == SaveStatus.Saved ? Result.Success() : Result.Failure(LeadErrors.FromSave(saved));
    }

    private async Task<Result<CompanyDetailDto>> SaveAndReturn(Guid id, CancellationToken ct)
    {
        var saved = await repository.SaveAsync(ct);
        return saved == SaveStatus.Saved ? Result<CompanyDetailDto>.Success((await repository.GetCompanyDetailAsync(id, ct))!) : Result<CompanyDetailDto>.Failure(LeadErrors.FromSave(saved));
    }

    private async Task<AppError?> ApplyAsync(Company company, CompanyInput input, CancellationToken ct)
    {
        var e = new FieldErrors();
        var name = e.Text("name", input.Name, 200, required: true);
        var legalName = e.Text("legalName", input.LegalName, 250);
        var taxId = e.Text("taxId", input.TaxId, 40);
        var website = e.Text("website", input.Website, 500);
        var rawDomain = e.Text("domain", input.Domain, 255);
        var domain = Normalize.Domain(rawDomain) ?? (rawDomain is null ? Normalize.Domain(website) : null);
        if (rawDomain is not null && domain is null) e.Add("domain", "Dominio no válido.");
        if (domain is not null && FreeMailDomains.Contains(domain)) e.Add("domain", "Es un dominio de correo personal; no identifica a una empresa.");
        var industry = e.Enum<Industry>("industry", input.Industry);
        var size = e.Enum<CompanySizeRange>("sizeRange", input.SizeRange);
        var icp = e.Enum<IcpFit>("icpFit", input.IcpFit);
        var country = e.Text("country", input.Country, 80); var state = e.Text("state", input.State, 120); var city = e.Text("city", input.City, 120);
        var linkedin = e.Text("linkedinUrl", input.LinkedinUrl, 500); var notes = e.Text("notes", input.Notes, 10000);
        var technologies = (input.Technologies ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (e.Any) return e.ToError();
        if (domain is not null && await repository.DomainInUseAsync(domain, company.Id, ct)) return Errors.Conflict("company_domain_exists", "Ya existe una empresa con ese dominio.");
        company.Name = name!; company.LegalName = legalName; company.TaxId = taxId; company.Domain = domain; company.Industry = industry; company.SizeRange = size;
        company.Country = country; company.State = state; company.City = city; company.Website = website; company.LinkedinUrl = linkedin;
        company.IcpFit = icp ?? IcpFit.Unknown; company.Technologies = technologies; company.Notes = notes;
        return null;
    }
}
