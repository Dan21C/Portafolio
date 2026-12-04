using System.Text;
using APX.Api;
using APX.Application.Leads;
using APX.Application.Leads.Import;
using APX.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace APX.Tests;

/// <summary>Importador de Hunter sin base de datos: lector CSV, detección del mapeo, valores y previsualización.</summary>
public sealed class HunterImportUnitTests
{
    private static readonly LeadOptions Leads = new(new CadencePolicy(), new LeadScoreWeights());
    internal static byte[] Sample(string run) => Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "hunter-export-sample.csv")).Replace("{run}", run));
    private static HunterImportService Service(HunterImportOptions? options = null) => new(null!, null!, Leads, options ?? HunterImportOptions.Default, TimeProvider.System);

    [Fact]
    public void Reads_quotes_escaped_quotes_line_breaks_and_semicolons()
    {
        var csv = "﻿Nombre;Cargo;Notas\r\nAna;\"Directora; Eventos\";\"Dijo \"\"hola\"\"\nen dos líneas\"\r\n;;\r\nLuis;Jefe\r\n";
        var table = CsvTable.Parse(Encoding.UTF8.GetBytes(csv));
        Assert.Equal(';', table.Delimiter);
        Assert.Equal(["Nombre", "Cargo", "Notas"], table.Headers);
        Assert.Equal(2, table.Rows.Count); // la fila vacía se ignora
        Assert.Equal("Directora; Eventos", table.Rows[0].Cells[1]);
        Assert.Equal("Dijo \"hola\"\nen dos líneas", table.Rows[0].Cells[2]);
        Assert.Equal(("Luis", "", 4), (table.Rows[1].Cells[0], table.Rows[1].Cells[2], table.Rows[1].Number));
    }

    [Fact]
    public void Reads_latin1_files_saved_from_excel()
    {
        var table = CsvTable.Parse(Encoding.Latin1.GetBytes("Nombre,Ciudad\nSofía,Bogotá\n"));
        Assert.Equal(("Sofía", "Bogotá"), (table.Rows[0].Cells[0], table.Rows[0].Cells[1]));
    }

    [Theory]
    [InlineData("a,b\n\"sin cerrar,1\n")]
    [InlineData("Email,email\nx,y\n")]
    [InlineData("")]
    public void Rejects_malformed_csv(string csv) => Assert.Throws<CsvFormatException>(() => CsvTable.Parse(Encoding.UTF8.GetBytes(csv)));

    [Fact]
    public void Detects_default_mapping_from_hunter_headers()
    {
        var mapping = ColumnMapping.Detect(CsvTable.Parse(Sample("x")), HunterImportOptions.Default).ToDto();
        Assert.Equal("Email address", mapping["email"]);
        Assert.Equal("First name", mapping["first_name"]);
        Assert.Equal("Full name", mapping["full_name"]);
        Assert.Equal("Position", mapping["job_title"]);
        Assert.Equal("Confidence score", mapping["confidence"]);
        Assert.Equal("Verification status", mapping["verification_status"]);
        Assert.Equal("Organization", mapping["company_name"]);
        Assert.Equal("Domain name", mapping["domain"]);
        Assert.Equal("Headcount", mapping["company_size"]);
        Assert.Equal("Phone number", mapping["phone"]);
        Assert.Null(mapping["website"]);
    }

    [Fact]
    public void Mapping_aliases_come_from_configuration()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Leads:HunterImport:Columns:email:0"] = "Correo corporativo", ["Leads:HunterImport:BatchSize"] = "10",
            ["Leads:HunterImport:IndustryKeywords:education:0"] = "colegio",
        }).Build();
        var options = LeadsConfiguration.LoadHunterImport(config);
        Assert.Equal(["Correo corporativo"], options.ColumnAliases[ImportField.Email]);
        Assert.Equal(HunterImportOptions.DefaultColumns[ImportField.FirstName], options.ColumnAliases[ImportField.FirstName]);
        Assert.Equal(10, options.BatchSize);
        Assert.Equal(Industry.Education, HunterValues.Industry("Colegio bilingüe", options));

        var table = CsvTable.Parse(Encoding.UTF8.GetBytes("Correo corporativo,Nombre\nana@x.co,Ana\n"));
        Assert.Equal("Correo corporativo", ColumnMapping.Detect(table, options).ToDto()["email"]);
        var invalid = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Leads:HunterImport:Columns:salary:0"] = "Salary" }).Build();
        Assert.Throws<InvalidOperationException>(() => LeadsConfiguration.LoadHunterImport(invalid));
    }

    [Fact]
    public void User_mapping_is_validated_against_the_file()
    {
        var table = CsvTable.Parse(Sample("x"));
        ColumnMapping.FromUser(table, new Dictionary<string, string?> { ["email"] = "email address", ["job_title"] = null }, out var ok);
        Assert.Empty(ok);
        ColumnMapping.FromUser(table, new Dictionary<string, string?> { ["email"] = "Correo", ["salary"] = "Headcount" }, out var errors);
        Assert.Contains("mapping.email", errors.Keys);
        Assert.Contains("mapping.salary", errors.Keys);
    }

    [Theory]
    [InlineData("valid", EmailStatus.Valid)]
    [InlineData("Accept All", EmailStatus.AcceptAll)]
    [InlineData("accept_all", EmailStatus.AcceptAll)]
    [InlineData("disposable", EmailStatus.Invalid)]
    [InlineData("webmail", EmailStatus.Unknown)]
    [InlineData("pendiente", null)]
    public void Maps_verification_status(string text, EmailStatus? expected) => Assert.Equal(expected, HunterValues.EmailStatus(text));

    [Theory]
    [InlineData("1-10", CompanySizeRange.From1To10)]
    [InlineData("51 - 200", CompanySizeRange.From51To200)]
    [InlineData("201-500", CompanySizeRange.From201To1000)]
    [InlineData("1,001-5,000", CompanySizeRange.Over1000)]
    [InlineData("10001+", CompanySizeRange.Over1000)]
    [InlineData("11_50", CompanySizeRange.From11To50)]
    [InlineData("muchos", null)]
    public void Maps_headcount(string text, CompanySizeRange? expected) => Assert.Equal(expected, HunterValues.CompanySize(text));

    [Theory]
    [InlineData("96", 96)]
    [InlineData("88%", 88)]
    [InlineData("0.75", 75)]
    [InlineData("150", null)]
    [InlineData("alta", null)]
    public void Maps_confidence(string text, int? expected) => Assert.Equal(expected, HunterValues.Confidence(text));

    [Fact]
    public void Maps_department_seniority_and_industry()
    {
        Assert.Equal(Department.Communications, HunterValues.Department("communication"));
        Assert.Equal(Department.Executive, HunterValues.Department("management"));
        Assert.Equal(Department.Other, HunterValues.Department("finance"));
        Assert.Equal(Seniority.Executive, HunterValues.Seniority("executive"));
        Assert.Equal(Industry.Tourism, HunterValues.Industry("Travel & Tourism", HunterImportOptions.Default));
        Assert.Equal(Industry.BankingInsurance, HunterValues.Industry("Banking", HunterImportOptions.Default));
        Assert.Equal(Industry.Other, HunterValues.Industry("Mining & Metals", HunterImportOptions.Default));
    }

    [Fact]
    public void Preview_shows_first_rows_detected_mapping_and_row_issues()
    {
        var result = Service(HunterImportOptions.Default with { PreviewRows = 4 }).Preview("hunter.csv", Sample("x"), null);
        Assert.True(result.Succeeded, result.Error?.Detail);
        var preview = result.Value!;
        Assert.Equal(10, preview.TotalRows);
        Assert.Equal(4, preview.Rows.Count);
        Assert.Equal(",", preview.Delimiter);
        Assert.Contains("Type", preview.UnmappedHeaders);
        Assert.Contains("Twitter handle", preview.UnmappedHeaders);
        Assert.Empty(preview.Warnings);
        Assert.Equal("ana.gomez@acme-x.co", preview.Rows[0].Values["email"]);
        Assert.Equal(4, preview.Rows[2].Row);
        Assert.Contains(preview.Rows[2].Issues, x => x.StartsWith("Correo no válido"));
    }

    [Fact]
    public void Preview_with_user_mapping_warns_when_email_is_not_mapped()
    {
        var preview = Service().Preview("hunter.csv", Sample("x"), new Dictionary<string, string?> { ["first_name"] = "First name" }).Value!;
        Assert.Null(preview.Mapping["email"]);
        Assert.Contains(preview.Warnings, x => x.Contains("correo"));
    }

    internal static byte[] Sheet(string run) => Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "apx-sheet-sample.csv")).Replace("{run}", run));

    [Fact]
    public void Detects_apx_sheet_profile_and_ignores_the_example_row()
    {
        var preview = Service().Preview("hoja.csv", Sheet("x"), null).Value!;
        Assert.Equal("apx_sheet", preview.Profile);
        Assert.Equal((7, 1), (preview.TotalRows, preview.IgnoredRows));
        Assert.Equal("Correo", preview.Mapping["email"]);
        Assert.Equal("Ciudad / país", preview.Mapping["city_country"]);
        Assert.Equal("Evento relacionado", preview.Mapping["event_name"]);
        Assert.Empty(preview.UnmappedHeaders);
        Assert.Equal(3, preview.Rows[0].Row); // la fila 2 (ejemplo) no aparece
        Assert.Contains(preview.Rows[6].Issues, x => x.Contains("Estado no reconocido"));
        Assert.Equal("hunter", Service().Preview("hunter.csv", Sample("x"), null).Value!.Profile);
        Assert.Equal("apx_sheet", Service().Preview("hunter.csv", Sample("x"), null, "apx_sheet").Value!.Profile); // el parámetro manda
        Assert.False(Service().Preview("hoja.csv", Sheet("x"), null, "excel").Succeeded);
    }

    [Theory]
    [InlineData("Laura Martínez Ruiz", "Laura", "Martínez Ruiz")]
    [InlineData("Pedro", "Pedro", null)]
    [InlineData("  Ana   María  López ", "Ana", "María  López")]
    public void Apx_sheet_splits_first_word_as_first_name(string name, string first, string? last) =>
        Assert.Equal((first, last), HunterImportService.SplitFirstWord(name));

    [Fact]
    public void Maps_apx_sheet_list_values()
    {
        var o = HunterImportOptions.Default;
        Assert.Equal([Industry.Tourism, Industry.Retail, Industry.BankingInsurance, Industry.BtlAgency, Industry.GovernmentGuild, Industry.Education, Industry.Technology, Industry.ConsumerGoods, Industry.Other],
            new[] { "Turismo", "Retail", "Banca y seguros", "Agencia BTL", "Gobierno y gremios", "Educación", "Tecnología", "Consumo masivo", "Otro" }.Select(x => HunterValues.Industry(x, o)!.Value));
        Assert.Equal([CompanySizeRange.From1To10, CompanySizeRange.From11To50, CompanySizeRange.From51To200, CompanySizeRange.From201To1000, CompanySizeRange.Over1000],
            new[] { "1-10", "11-50", "51-200", "201-1000", "1000+" }.Select(x => HunterValues.CompanySize(x)!.Value));
        Assert.Equal([Department.Marketing, Department.Communications, Department.Executive, Department.Events, Department.Purchasing],
            new[] { "Marketing", "Comunicaciones", "Gerencia", "Eventos", "Compras" }.Select(x => HunterValues.Department(x)!.Value));
        Assert.Equal([EmailStatus.Valid, EmailStatus.Unknown, EmailStatus.Invalid], new[] { "Válido", "Revisar", "Inválido" }.Select(x => HunterValues.EmailStatus(x)!.Value));
        Assert.Equal([LifecycleStatus.New, LifecycleStatus.Contacted, LifecycleStatus.Replied, LifecycleStatus.Qualified, LifecycleStatus.Discarded, LifecycleStatus.DoNotContact],
            new[] { "Nuevo", "Contactado", "Respondió", "Interesado", "Descartado", "No contactar" }.Select(x => HunterValues.LeadStatus(x)!.Value));
    }

    [Fact]
    public void Preview_rejects_files_that_are_not_csv_or_too_large()
    {
        Assert.False(Service().Preview("hunter.xlsx", Sample("x"), null).Succeeded);
        Assert.False(Service(HunterImportOptions.Default with { MaxFileBytes = 100 }).Preview("hunter.csv", Sample("x"), null).Succeeded);
    }
}

public sealed partial class LeadsApplicationTests
{
    private static HunterImportService Importer(Scope s, int batchSize = 3) =>
        new(s.Repository, s.Contacts, Options, HunterImportOptions.Default with { BatchSize = batchSize }, TimeProvider.System);

    private static async Task<ImportBatchDto> Import(byte[] content, string? consent = null, Guid? segmentId = null)
    {
        await using var s = await NewScope();
        var result = await Importer(s).ConfirmAsync(new("hunter-export.csv", content, null, null, segmentId, null, consent), Actor.User(BaseSalesUserId), default);
        Assert.True(result.Succeeded, result.Error?.Detail);
        return result.Value!;
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Hunter_import_creates_dedups_skips_blocked_and_reports_each_row()
    {
        var run = Unique("r").ToLowerInvariant();
        // Contacto que ya pidió no ser contactado: la reimportación se omite con el motivo.
        var blocked = await Create(Input($"bloqueado@acme-{run}.co"));
        await Interact(blocked.Id, "inbound", "unsubscribe_request");

        var batch = await Import(HunterImportUnitTests.Sample(run));
        Assert.Equal("completed", batch.Status);
        Assert.Equal((10, 6, 0, 2, 2), (batch.TotalRows, batch.CreatedCount, batch.UpdatedCount, batch.SkippedCount, batch.ErrorCount));
        Assert.Equal("Hunter – carga CSV", batch.SourceName);
        Assert.Contains(batch.Issues, x => x is { Row: 4, Result: "error" } && x.Reason.StartsWith("Correo no válido"));
        Assert.Contains(batch.Issues, x => x is { Row: 6, Result: "skipped" } && x.Reason.Contains("fila 2"));
        Assert.Contains(batch.Issues, x => x is { Row: 9, Result: "error" } && x.Reason.Contains("nombre o una empresa"));
        Assert.Contains(batch.Issues, x => x is { Row: 11, Result: "skipped" } && x.Reason.Contains("do_not_contact"));

        await using var db = Db();
        var contacts = await db.Contacts.Include(x => x.Company).Include(x => x.StatusHistory).Where(x => x.Email!.Contains(run)).ToListAsync();
        var ana = contacts.Single(x => x.Email == $"ana.gomez@acme-{run}.co");
        Assert.Equal(("Ana", "Gómez", "Gerente de Mercadeo"), (ana.FirstName, ana.LastName, ana.JobTitle)); // la fila repetida no pisa el cargo
        Assert.Equal((EmailStatus.Valid, 96, false), (ana.EmailStatus, ana.HunterConfidence, ana.NeedsReview));
        Assert.Equal((Department.Marketing, Seniority.Executive, "+573105550101"), (ana.Department, ana.Seniority, ana.Phone));
        Assert.Equal((ConsentStatus.Unknown, false), (ana.ConsentStatus, ana.MarketingConsent));
        Assert.Equal(Guid.Parse("71000000-0000-4000-8000-000000000002"), ana.SourceId);
        Assert.NotNull(ana.OwnerId); Assert.NotNull(ana.NextStepAt);
        Assert.Contains(ana.StatusHistory, x => x.Reason!.Contains("fila 2"));
        Assert.Equal((Industry.Tourism, CompanySizeRange.From51To200, "Bogotá", "Colombia"), (ana.Company!.Industry, ana.Company.SizeRange, ana.Company.City, ana.Company.Country));

        var luis = contacts.Single(x => x.Email == $"luis.rojas@acme-{run}.co");
        Assert.Equal(ana.CompanyId, luis.CompanyId); // misma empresa por dominio, en el mismo lote
        Assert.True(luis.NeedsReview); // accept_all
        Assert.Equal(LifecycleStatus.Discarded, contacts.Single(x => x.Email == $"marta.diaz@acme-{run}.co").LifecycleStatus); // correo inválido
        var carlos = contacts.Single(x => x.Email == $"carlos.{run}@gmail.com");
        Assert.Equal(($"Freelance {run}", null), (carlos.Company!.Name, carlos.Company.Domain)); // correo personal: empresa sin dominio
        var sofia = contacts.Single(x => x.Email == $"sofia.perez@feria-{run}.com.co");
        Assert.Equal(("Directora, Eventos y Ferias", $"Feria \"Expo\" {run}", Industry.BtlAgency, CompanySizeRange.From201To1000), (sofia.JobTitle, sofia.Company!.Name, sofia.Company.Industry, sofia.Company.SizeRange));
        var fernando = contacts.Single(x => x.Email == $"fernando.perez@banco-{run}.co");
        Assert.Equal(("Pérez Ñúñez", Industry.BankingInsurance, CompanySizeRange.Over1000), (fernando.LastName, fernando.Company!.Industry, fernando.Company.SizeRange));
        Assert.Equal(LifecycleStatus.DoNotContact, contacts.Single(x => x.Id == blocked.Id).LifecycleStatus);
        Assert.Equal(1, await db.Companies.CountAsync(x => x.Domain == $"acme-{run}.co"));

        // Reimportar el mismo archivo no duplica nada.
        var again = await Import(HunterImportUnitTests.Sample(run));
        Assert.Equal((0, 0, 8, 2), (again.CreatedCount, again.UpdatedCount, again.SkippedCount, again.ErrorCount));
        Assert.Equal(contacts.Count, await db.Contacts.CountAsync(x => x.Email!.Contains(run)));

        await using var s = await NewScope();
        var csv = (await Importer(s).ErrorsCsvAsync(batch.Id, default)).Value!;
        Assert.StartsWith("fila,correo,resultado,motivo", csv);
        Assert.Contains("omitida", csv);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Hunter_import_only_fills_empty_fields_of_existing_contacts()
    {
        var run = Unique("u").ToLowerInvariant();
        var existing = await Create(Input($"maria@empresa-{run}.co", firstName: "María") with { JobTitle = "Cargo editado a mano", LinkedinUrl = null, EmailStatus = null, HunterConfidence = null, Department = null });
        var csv = $"Email,First name,Position,LinkedIn URL,Verification status,Confidence score,Department\nmaria@empresa-{run}.co,Mariana,Gerente,https://linkedin.com/in/maria-{run},valid,93,events\n";
        var batch = await Import(Encoding.UTF8.GetBytes(csv), consent: "legitimate_interest");
        Assert.Equal((0, 1, 0, 0), (batch.CreatedCount, batch.UpdatedCount, batch.SkippedCount, batch.ErrorCount));

        await using var db = Db();
        var maria = await db.Contacts.SingleAsync(x => x.Id == existing.Id);
        Assert.Equal(("María", "Cargo editado a mano"), (maria.FirstName, maria.JobTitle)); // lo editado a mano no se pisa
        Assert.Equal(($"https://linkedin.com/in/maria-{run}", EmailStatus.Valid, 93, Department.Events), (maria.LinkedinUrl, maria.EmailStatus, maria.HunterConfidence, maria.Department));
        Assert.Equal(ConsentStatus.LegitimateInterest, maria.ConsentStatus);
        Assert.True(ContactRules.HasMarketingBasis(maria));
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Hunter_import_validates_options_before_processing()
    {
        await using var s = await NewScope();
        var content = Encoding.UTF8.GetBytes("Nombre,Cargo\nAna,Jefe\n");
        var noEmail = await Importer(s).ConfirmAsync(new("x.csv", content, null, null, null, null, null), Actor.User(BaseSalesUserId), default);
        Assert.Contains("mapping.email", noEmail.Error!.Errors!.Keys);
        var optedIn = await Importer(s).ConfirmAsync(new("x.csv", HunterImportUnitTests.Sample("v"), null, null, Guid.NewGuid(), null, "opted_in"), Actor.User(BaseSalesUserId), default);
        Assert.Contains("consentStatus", optedIn.Error!.Errors!.Keys);
        Assert.Contains("segmentId", optedIn.Error!.Errors!.Keys);
    }

    [IntegrationFact][Trait("Category", "Integration")]
    public async Task Apx_sheet_import_maps_names_places_statuses_events_and_notes()
    {
        var run = Unique("h").ToLowerInvariant();
        var expo = new LeadEvent { Id = Guid.NewGuid(), Name = $"Expo {run}", NormalizedName = Normalize.Name($"Expo {run}"), Sources = ["https://expo.test"], CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        await using (var setup = Db()) { setup.LeadEvents.Add(expo); await setup.SaveChangesAsync(); }

        var batch = await Import(HunterImportUnitTests.Sheet(run));
        Assert.Equal((7, 7, 0, 0, 0), (batch.TotalRows, batch.CreatedCount, batch.UpdatedCount, batch.SkippedCount, batch.ErrorCount));
        var warning = Assert.Single(batch.Issues);
        Assert.Equal((4, "warning"), (warning.Row, warning.Result));
        Assert.Contains($"Feria Inexistente {run}", warning.Reason);

        await using var db = Db();
        var contacts = await db.Contacts.Include(x => x.Company).Where(x => x.Email!.Contains(run)).ToDictionaryAsync(x => x.Email!.Split('@')[0]);
        Assert.DoesNotContain("ejemplo", contacts.Keys);
        var laura = contacts["laura"];
        Assert.Equal(("Laura", "Martínez Ruiz", expo.Id, LifecycleStatus.New), (laura.FirstName, laura.LastName, laura.EventId, laura.LifecycleStatus));
        Assert.Equal(("Cartagena", "Colombia", Industry.Tourism, CompanySizeRange.From51To200), (laura.Company!.City, laura.Company.Country, laura.Company.Industry, laura.Company.SizeRange));
        Assert.Equal("Le interesa una pantalla interactiva\nOrigen: Referido de feria\nFecha de registro: 2026-11-20", laura.Notes);
        Assert.Equal(Guid.Parse("71000000-0000-4000-8000-000000000002"), laura.SourceId); // Origen no cambia la fuente
        var pedro = contacts["pedro"];
        Assert.Equal(("Pedro", null, null, LifecycleStatus.Contacted, true), (pedro.FirstName, pedro.LastName, pedro.EventId, pedro.LifecycleStatus, pedro.NeedsReview));
        Assert.Equal((Department.Purchasing, CompanySizeRange.Over1000, Industry.BankingInsurance), (pedro.Department, pedro.Company!.SizeRange, pedro.Company.Industry));
        var camila = contacts["camila"];
        Assert.Equal((LifecycleStatus.Discarded, "Importado de hoja", EmailStatus.Invalid, "Medellín", null), (camila.LifecycleStatus, camila.DiscardReason, camila.EmailStatus, camila.Company!.City, camila.Company.Country));
        Assert.Equal(LifecycleStatus.DoNotContact, contacts["jorge"].LifecycleStatus);
        Assert.Equal(Industry.ConsumerGoods, contacts["jorge"].Company!.Industry);
        Assert.Equal((LifecycleStatus.Qualified, true), (contacts["diana"].LifecycleStatus, contacts["diana"].NextStepAt is not null));
        Assert.Equal(LifecycleStatus.Replied, contacts["andres"].LifecycleStatus);
        Assert.Equal(LifecycleStatus.New, contacts["valentina"].LifecycleStatus); // estado no reconocido
        var history = await db.ContactStatusHistory.Where(x => x.ContactId == camila.Id).SingleAsync();
        Assert.Equal((LifecycleStatus.Discarded, true), (history.ToStatus, history.Reason!.StartsWith("Importado de hoja")));

        await using var s = await NewScope();
        Assert.Contains("aviso", (await Importer(s).ErrorsCsvAsync(batch.Id, default)).Value!);
    }
}
