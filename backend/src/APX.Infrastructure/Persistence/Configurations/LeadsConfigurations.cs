using APX.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace APX.Infrastructure.Persistence.Configurations;

internal static class LeadsMapping
{
    public static void Audit<T>(this EntityTypeBuilder<T> b) where T : class, IAuditable
    {
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz");
        b.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");
    }
    public static void SoftDelete<T>(this EntityTypeBuilder<T> b) where T : class, ISoftDeletable
    {
        b.Property(x => x.DeletedAt).HasColumnName("deleted_at").HasColumnType("timestamptz");
        b.HasQueryFilter(x => x.DeletedAt == null);
    }
    public static PropertyBuilder<string> Text<T>(this EntityTypeBuilder<T> b, System.Linq.Expressions.Expression<Func<T, string>> p, string column, int max) where T : class => b.Property(p).HasColumnName(column).HasMaxLength(max).IsRequired();
    public static PropertyBuilder<string?> OptText<T>(this EntityTypeBuilder<T> b, System.Linq.Expressions.Expression<Func<T, string?>> p, string column, int? max = null) where T : class { var prop = b.Property(p).HasColumnName(column); if (max is { } m) prop.HasMaxLength(m); return prop; }
    public static void Time<T>(this EntityTypeBuilder<T> b, System.Linq.Expressions.Expression<Func<T, DateTimeOffset?>> p, string column) where T : class => b.Property(p).HasColumnName(column).HasColumnType("timestamptz");
}

public sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> b)
    {
        const string t = "companies";
        b.ToTable(t); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Text(x => x.Name, "name", 200); b.OptText(x => x.LegalName, "legal_name", 250); b.OptText(x => x.TaxId, "tax_id", 40); b.OptText(x => x.Domain, "domain", 253);
        b.SnakeEnum(x => x.Industry, "industry", t); b.SnakeEnum(x => x.SizeRange, "size_range", t); b.SnakeEnum(x => x.IcpFit, "icp_fit", t);
        b.OptText(x => x.Country, "country", 80); b.OptText(x => x.State, "state", 120); b.OptText(x => x.City, "city", 120);
        b.OptText(x => x.Website, "website", 500); b.OptText(x => x.LinkedinUrl, "linkedin_url", 500);
        b.Property(x => x.Technologies).HasColumnName("technologies").HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]");
        b.OptText(x => x.Notes, "notes", 4000);
        b.Audit(); b.SoftDelete(); b.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        b.HasIndex(x => x.Domain).IsUnique().HasFilter("domain IS NOT NULL AND deleted_at IS NULL").HasDatabaseName("ux_companies_domain");
        b.HasIndex(x => x.Name).HasDatabaseName("ix_companies_name");
    }
}

public sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> b)
    {
        const string t = "contacts";
        b.ToTable(t, x =>
        {
            x.HasCheckConstraint("ck_contacts_reachable", "email IS NOT NULL OR phone IS NOT NULL");
            x.HasCheckConstraint("ck_contacts_identified", "first_name IS NOT NULL OR last_name IS NOT NULL OR company_id IS NOT NULL");
            x.HasCheckConstraint("ck_contacts_hunter_confidence", "hunter_confidence IS NULL OR hunter_confidence BETWEEN 0 AND 100");
            x.HasCheckConstraint("ck_contacts_attempts", "attempts_count >= 0");
            x.HasCheckConstraint("ck_contacts_discard_reason", "lifecycle_status <> 'discarded' OR discard_reason IS NOT NULL");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.CompanyId).HasColumnName("company_id");
        b.OptText(x => x.FirstName, "first_name", 120); b.OptText(x => x.LastName, "last_name", 120); b.OptText(x => x.JobTitle, "job_title", 200);
        b.SnakeEnum(x => x.Department, "department", t); b.SnakeEnum(x => x.Seniority, "seniority", t); b.SnakeEnum(x => x.DecisionRole, "decision_role", t);
        b.OptText(x => x.Email, "email", 320); b.SnakeEnum(x => x.EmailStatus, "email_status", t); b.Property(x => x.HunterConfidence).HasColumnName("hunter_confidence");
        b.OptText(x => x.Phone, "phone", 32); b.Property(x => x.HasWhatsapp).HasColumnName("has_whatsapp"); b.Property(x => x.WhatsappOptIn).HasColumnName("whatsapp_opt_in"); b.Time(x => x.WhatsappOptInAt, "whatsapp_opt_in_at");
        b.OptText(x => x.LinkedinUrl, "linkedin_url", 500);
        b.SnakeEnum(x => x.LifecycleStatus, "lifecycle_status", t); b.OptText(x => x.DiscardReason, "discard_reason", 500);
        b.SnakeEnum(x => x.ConsentStatus, "consent_status", t); b.Time(x => x.ConsentAt, "consent_at"); b.OptText(x => x.ConsentSource, "consent_source", 200);
        b.Property(x => x.MarketingConsent).HasColumnName("marketing_consent").HasDefaultValue(false); b.Time(x => x.MarketingConsentAt, "marketing_consent_at");
        b.Property(x => x.SourceId).HasColumnName("source_id"); b.Property(x => x.SegmentId).HasColumnName("segment_id"); b.Property(x => x.EventId).HasColumnName("event_id");
        b.OptText(x => x.UtmSource, "utm_source", 200); b.OptText(x => x.UtmMedium, "utm_medium", 200); b.OptText(x => x.UtmCampaign, "utm_campaign", 200); b.OptText(x => x.UtmContent, "utm_content", 200); b.OptText(x => x.UtmTerm, "utm_term", 200);
        b.Property(x => x.OwnerId).HasColumnName("owner_id"); b.Property(x => x.LeadScore).HasColumnName("lead_score"); b.Property(x => x.NeedsReview).HasColumnName("needs_review");
        b.Property(x => x.AttemptsCount).HasColumnName("attempts_count"); b.Time(x => x.FirstContactAt, "first_contact_at"); b.Time(x => x.LastContactAt, "last_contact_at"); b.Time(x => x.LastReplyAt, "last_reply_at");
        b.Time(x => x.NextStepAt, "next_step_at"); b.OptText(x => x.NextStepNote, "next_step_note", 500);
        b.Property(x => x.SequenceId).HasColumnName("sequence_id"); b.Property(x => x.SequenceStep).HasColumnName("sequence_step");
        b.Property(x => x.Tags).HasColumnName("tags").HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]"); b.OptText(x => x.Notes, "notes", 4000);
        b.Audit(); b.SoftDelete(); b.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        b.Ignore(x => x.DomainEvents); b.Ignore(x => x.DisplayName);
        b.HasOne(x => x.Company).WithMany(x => x.Contacts).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Segment).WithMany().HasForeignKey(x => x.SegmentId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Sequence).WithMany().HasForeignKey(x => x.SequenceId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => x.Email).IsUnique().HasFilter("email IS NOT NULL AND deleted_at IS NULL").HasDatabaseName("ux_contacts_email");
        b.HasIndex(x => x.LifecycleStatus).HasDatabaseName("ix_contacts_lifecycle_status");
        b.HasIndex(x => x.OwnerId).HasDatabaseName("ix_contacts_owner_id");
        b.HasIndex(x => x.NextStepAt).HasDatabaseName("ix_contacts_next_step_at");
        b.HasIndex(x => x.SegmentId).HasDatabaseName("ix_contacts_segment_id");
        b.HasIndex(x => x.EventId).HasDatabaseName("ix_contacts_event_id");
        b.HasIndex(x => x.CompanyId).HasDatabaseName("ix_contacts_company_id");
        b.HasIndex(x => x.SourceId).HasDatabaseName("ix_contacts_source_id");
        b.HasIndex(x => x.Phone).HasDatabaseName("ix_contacts_phone");
    }
}

public sealed class InteractionConfiguration : IEntityTypeConfiguration<Interaction>
{
    public void Configure(EntityTypeBuilder<Interaction> b)
    {
        const string t = "interactions";
        b.ToTable(t); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ContactId).HasColumnName("contact_id"); b.Property(x => x.OpportunityId).HasColumnName("opportunity_id"); b.Property(x => x.UserId).HasColumnName("user_id");
        b.SnakeEnum(x => x.Channel, "channel", t); b.SnakeEnum(x => x.Direction, "direction", t); b.SnakeEnum(x => x.Outcome, "outcome", t);
        b.OptText(x => x.Subject, "subject", 500); b.OptText(x => x.Content, "content", 20000);
        b.Property(x => x.OccurredAt).HasColumnName("occurred_at").HasColumnType("timestamptz");
        b.OptText(x => x.ExternalMessageId, "external_message_id", 300);
        b.SnakeEnum(x => x.CreatedByType, "created_by_type", t); b.OptText(x => x.CreatedByAgent, "created_by_agent", 120);
        b.OptText(x => x.Campaign, "campaign", 200); b.Property(x => x.EventId).HasColumnName("event_id"); b.OptText(x => x.Sender, "sender", 320); b.Property(x => x.InReplyToId).HasColumnName("in_reply_to_id");
        b.Audit(); b.Ignore(x => x.IsReply);
        b.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.InReplyTo).WithMany().HasForeignKey(x => x.InReplyToId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.ContactId, x.Campaign, x.OccurredAt }).HasFilter("campaign IS NOT NULL").HasDatabaseName("ix_interactions_contact_campaign_occurred_at");
        b.HasIndex(x => x.EventId).HasDatabaseName("ix_interactions_event_id");
        b.HasIndex(x => x.InReplyToId).HasDatabaseName("ix_interactions_in_reply_to_id");
        b.HasOne(x => x.Contact).WithMany(x => x.Interactions).HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Opportunity).WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.Channel, x.ExternalMessageId }).IsUnique().HasFilter("external_message_id IS NOT NULL").HasDatabaseName("ux_interactions_channel_external_message_id");
        b.HasIndex(x => new { x.ContactId, x.OccurredAt }).HasDatabaseName("ix_interactions_contact_occurred_at");
        b.HasIndex(x => x.OpportunityId).HasDatabaseName("ix_interactions_opportunity_id");
    }
}

public sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> b)
    {
        const string t = "opportunities";
        b.ToTable(t, x =>
        {
            x.HasCheckConstraint("ck_opportunities_probability", "probability IS NULL OR probability BETWEEN 0 AND 100");
            x.HasCheckConstraint("ck_opportunities_estimated_value", "estimated_value IS NULL OR estimated_value >= 0");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.CompanyId).HasColumnName("company_id"); b.Property(x => x.ContactId).HasColumnName("contact_id"); b.Property(x => x.OwnerId).HasColumnName("owner_id");
        b.Text(x => x.Title, "title", 250); b.SnakeEnum(x => x.ServiceType, "service_type", t);
        b.Property(x => x.EstimatedValue).HasColumnName("estimated_value").HasPrecision(18, 2);
        b.Property(x => x.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired().HasDefaultValue(LeadDefaults.Currency);
        b.SnakeEnum(x => x.Stage, "stage", t); b.Property(x => x.Probability).HasColumnName("probability");
        b.Property(x => x.ExpectedCloseDate).HasColumnName("expected_close_date"); b.OptText(x => x.LostReason, "lost_reason", 500);
        b.Property(x => x.EventId).HasColumnName("event_id");
        b.Audit(); b.SoftDelete(); b.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Contact).WithMany(x => x.Opportunities).HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => x.Stage).HasDatabaseName("ix_opportunities_stage");
        b.HasIndex(x => x.ContactId).HasDatabaseName("ix_opportunities_contact_id");
        b.HasIndex(x => x.CompanyId).HasDatabaseName("ix_opportunities_company_id");
        b.HasIndex(x => x.OwnerId).HasDatabaseName("ix_opportunities_owner_id");
    }
}

public sealed class LeadSourceConfiguration : IEntityTypeConfiguration<LeadSource>
{
    public void Configure(EntityTypeBuilder<LeadSource> b)
    {
        const string t = "lead_sources";
        b.ToTable(t, x => x.HasCheckConstraint("ck_lead_sources_cost", "cost >= 0")); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.SnakeEnum(x => x.Type, "type", t); b.Text(x => x.Name, "name", 150); b.OptText(x => x.Detail, "detail", 500); b.OptText(x => x.Campaign, "campaign", 200);
        b.Property(x => x.Cost).HasColumnName("cost").HasPrecision(18, 2).HasDefaultValue(0m);
        b.Audit();
        b.HasIndex(x => x.Name).IsUnique().HasDatabaseName("ux_lead_sources_name");
    }
}

public sealed class LeadEventConfiguration : IEntityTypeConfiguration<LeadEvent>
{
    public void Configure(EntityTypeBuilder<LeadEvent> b)
    {
        const string t = "events";
        b.ToTable(t, x =>
        {
            x.HasCheckConstraint("ck_events_relevance_score", "relevance_score IS NULL OR relevance_score BETWEEN 1 AND 5");
            x.HasCheckConstraint("ck_events_dates", "start_date IS NULL OR end_date IS NULL OR end_date >= start_date");
            x.HasCheckConstraint("ck_events_agent_sources", "created_by_type <> 'agent' OR jsonb_array_length(sources) > 0");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Text(x => x.Name, "name", 250); b.Text(x => x.NormalizedName, "normalized_name", 250); b.Property(x => x.Edition).HasColumnName("edition");
        b.OptText(x => x.Organizer, "organizer", 250); b.OptText(x => x.Website, "website", 500);
        b.SnakeEnum(x => x.Category, "category", t); b.OptText(x => x.Country, "country", 80); b.OptText(x => x.City, "city", 120);
        b.Property(x => x.VenueId).HasColumnName("venue_id"); b.SnakeEnum(x => x.Format, "format", t);
        b.Property(x => x.StartDate).HasColumnName("start_date"); b.Property(x => x.EndDate).HasColumnName("end_date"); b.Property(x => x.ExhibitorDeadline).HasColumnName("exhibitor_deadline");
        b.SnakeEnum(x => x.AudienceType, "audience_type", t); b.Property(x => x.Sectors).HasColumnName("sectors").HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]"); b.OptText(x => x.AudienceProfile, "audience_profile", 2000);
        b.Property(x => x.EstimatedAttendees).HasColumnName("estimated_attendees"); b.Property(x => x.EstimatedExhibitors).HasColumnName("estimated_exhibitors"); b.OptText(x => x.AttendanceSource, "attendance_source", 500);
        b.OptText(x => x.ExhibitorListUrl, "exhibitor_list_url", 500); b.Property(x => x.RelevanceScore).HasColumnName("relevance_score"); b.OptText(x => x.RelevanceReason, "relevance_reason", 2000);
        b.Property(x => x.Sources).HasColumnName("sources").HasColumnType("jsonb").HasConversion(JsonList.Converter, JsonList.Comparer).HasDefaultValueSql("'[]'::jsonb");
        b.SnakeEnum(x => x.Confidence, "confidence", t); b.SnakeEnum(x => x.Status, "status", t); b.SnakeEnum(x => x.Impact, "impact", t); b.OptText(x => x.Notes, "notes", 4000); b.Time(x => x.LastVerifiedAt, "last_verified_at");
        b.SnakeEnum(x => x.CreatedByType, "created_by_type", t); b.OptText(x => x.CreatedByAgent, "created_by_agent", 120);
        b.Audit(); b.SoftDelete(); b.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        b.HasOne(x => x.Venue).WithMany().HasForeignKey(x => x.VenueId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.NormalizedName, x.Edition, x.City }).IsUnique().AreNullsDistinct(false).HasFilter("deleted_at IS NULL").HasDatabaseName("ux_events_name_edition_city");
        b.HasIndex(x => new { x.Status, x.StartDate }).HasDatabaseName("ix_events_status_start_date");
    }
}

public sealed class VenueConfiguration : IEntityTypeConfiguration<Venue>
{
    public void Configure(EntityTypeBuilder<Venue> b)
    {
        b.ToTable("venues", x => x.HasCheckConstraint("ck_venues_capacity", "capacity IS NULL OR capacity > 0")); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Text(x => x.Name, "name", 250); b.Text(x => x.NormalizedName, "normalized_name", 250); b.OptText(x => x.City, "city", 120); b.OptText(x => x.Country, "country", 80);
        b.Property(x => x.Capacity).HasColumnName("capacity"); b.OptText(x => x.Website, "website", 500);
        b.OptText(x => x.Address, "address", 300); b.OptText(x => x.Notes, "notes", 4000);
        b.Audit(); b.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        b.HasIndex(x => new { x.NormalizedName, x.City }).IsUnique().AreNullsDistinct(false).HasDatabaseName("ux_venues_name_city");
    }
}

public sealed class SegmentConfiguration : IEntityTypeConfiguration<Segment>
{
    public void Configure(EntityTypeBuilder<Segment> b)
    {
        const string t = "segments";
        b.ToTable(t, x =>
        {
            x.HasCheckConstraint("ck_segments_lead_cap", "lead_cap IS NULL OR lead_cap > 0");
            x.HasCheckConstraint("ck_segments_filters_version", "filters ? 'version'");
            x.HasCheckConstraint("ck_segments_approval", "status NOT IN ('approved', 'running') OR approved_at IS NOT NULL");
        });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Text(x => x.Name, "name", 200); b.Property(x => x.EventId).HasColumnName("event_id"); b.SnakeEnum(x => x.Status, "status", t);
        b.Property(x => x.Filters).HasColumnName("filters").HasColumnType("jsonb").IsRequired();
        b.OptText(x => x.MessageAngle, "message_angle", 4000); b.Property(x => x.LeadCap).HasColumnName("lead_cap"); b.Property(x => x.Priority).HasColumnName("priority");
        b.Property(x => x.SequenceId).HasColumnName("sequence_id"); b.Property(x => x.ApprovedBy).HasColumnName("approved_by"); b.Time(x => x.ApprovedAt, "approved_at");
        b.SnakeEnum(x => x.CreatedByType, "created_by_type", t); b.OptText(x => x.CreatedByAgent, "created_by_agent", 120);
        b.Audit(); b.SoftDelete(); b.Property(x => x.Version).HasColumnName("xmin").IsRowVersion();
        b.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Sequence).WithMany().HasForeignKey(x => x.SequenceId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.ApprovedByUser).WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => x.Status).HasDatabaseName("ix_segments_status");
        b.HasIndex(x => x.Filters).HasMethod("gin").HasDatabaseName("ix_segments_filters");
    }
}

public sealed class SequenceConfiguration : IEntityTypeConfiguration<Sequence>
{
    public void Configure(EntityTypeBuilder<Sequence> b)
    {
        b.ToTable("sequences"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Text(x => x.Name, "name", 200); b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Audit(); b.SoftDelete();
    }
}

public sealed class SequenceStepConfiguration : IEntityTypeConfiguration<SequenceStep>
{
    public void Configure(EntityTypeBuilder<SequenceStep> b)
    {
        const string t = "sequence_steps";
        b.ToTable(t, x => { x.HasCheckConstraint("ck_sequence_steps_order", "step_order > 0"); x.HasCheckConstraint("ck_sequence_steps_day_offset", "day_offset >= 0"); });
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.SequenceId).HasColumnName("sequence_id"); b.Property(x => x.StepOrder).HasColumnName("step_order"); b.Property(x => x.DayOffset).HasColumnName("day_offset");
        b.SnakeEnum(x => x.Channel, "channel", t); b.OptText(x => x.TemplateSubject, "template_subject", 500); b.OptText(x => x.TemplateBody, "template_body", 20000); b.OptText(x => x.AiPrompt, "ai_prompt", 8000);
        b.Audit();
        b.HasOne(x => x.Sequence).WithMany(x => x.Steps).HasForeignKey(x => x.SequenceId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.SequenceId, x.StepOrder }).IsUnique().HasDatabaseName("ux_sequence_steps_sequence_order");
    }
}

public sealed class ContactStatusHistoryConfiguration : IEntityTypeConfiguration<ContactStatusHistory>
{
    public void Configure(EntityTypeBuilder<ContactStatusHistory> b)
    {
        const string t = "contact_status_history";
        b.ToTable(t); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.ContactId).HasColumnName("contact_id");
        b.SnakeEnum(x => x.FromStatus, "from_status", t); b.SnakeEnum(x => x.ToStatus, "to_status", t);
        b.OptText(x => x.Reason, "reason", 500);
        b.SnakeEnum(x => x.ChangedByType, "changed_by_type", t); b.Property(x => x.ChangedByUserId).HasColumnName("changed_by_user_id"); b.OptText(x => x.ChangedByAgent, "changed_by_agent", 120);
        b.Property(x => x.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamptz");
        b.HasOne(x => x.Contact).WithMany(x => x.StatusHistory).HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ChangedByUser).WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.ContactId, x.ChangedAt }).HasDatabaseName("ix_contact_status_history_contact_changed_at");
    }
}

public sealed class ImportBatchConfiguration : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> b)
    {
        const string t = "import_batches";
        b.ToTable(t, x => x.HasCheckConstraint("ck_import_batches_counts", "total_rows >= 0 AND created_count >= 0 AND updated_count >= 0 AND skipped_count >= 0 AND error_count >= 0"));
        b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.SourceId).HasColumnName("source_id"); b.Text(x => x.FileName, "file_name", 260); b.SnakeEnum(x => x.Status, "status", t);
        b.Property(x => x.TotalRows).HasColumnName("total_rows"); b.Property(x => x.CreatedCount).HasColumnName("created_count"); b.Property(x => x.UpdatedCount).HasColumnName("updated_count");
        b.Property(x => x.SkippedCount).HasColumnName("skipped_count"); b.Property(x => x.ErrorCount).HasColumnName("error_count");
        b.Property(x => x.Errors).HasColumnName("errors").HasColumnType("jsonb").IsRequired();
        b.Property(x => x.CreatedBy).HasColumnName("created_by"); b.Property(x => x.SegmentId).HasColumnName("segment_id"); b.Property(x => x.EventId).HasColumnName("event_id");
        b.Audit();
        b.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Segment).WithMany().HasForeignKey(x => x.SegmentId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => x.CreatedAt).HasDatabaseName("ix_import_batches_created_at");
    }
}

public sealed class ApiClientConfiguration : IEntityTypeConfiguration<ApiClient>
{
    public void Configure(EntityTypeBuilder<ApiClient> b)
    {
        b.ToTable("api_clients"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Text(x => x.Name, "name", 120); b.Text(x => x.KeyHash, "key_hash", 128); b.Text(x => x.KeyPrefix, "key_prefix", 16);
        b.Property(x => x.Scopes).HasColumnName("scopes").HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]"); b.Property(x => x.IsActive).HasColumnName("is_active"); b.Time(x => x.LastUsedAt, "last_used_at");
        b.Audit();
        b.HasIndex(x => x.KeyHash).IsUnique().HasDatabaseName("ux_api_clients_key_hash");
        b.HasIndex(x => x.Name).IsUnique().HasDatabaseName("ux_api_clients_name");
    }
}

public sealed class OutboundWebhookConfiguration : IEntityTypeConfiguration<OutboundWebhook>
{
    public void Configure(EntityTypeBuilder<OutboundWebhook> b)
    {
        b.ToTable("outbound_webhooks"); b.HasKey(x => x.Id); b.Property(x => x.Id).HasColumnName("id");
        b.Text(x => x.Url, "url", 1000); b.Property(x => x.Events).HasColumnName("events").HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]");
        b.Text(x => x.SecretHash, "secret_hash", 128); b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Audit();
    }
}
