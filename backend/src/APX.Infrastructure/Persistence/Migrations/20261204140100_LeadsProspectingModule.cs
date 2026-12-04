using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace APX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LeadsProspectingModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "contact_id",
                table: "project_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "api_clients",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    key_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    key_prefix = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    scopes = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]"),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    last_used_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_clients", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "companies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    legal_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    tax_id = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    domain = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: true),
                    industry = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    size_range = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    country = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    state = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    city = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    website = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    linkedin_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    icp_fit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    technologies = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]"),
                    notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_companies", x => x.id);
                    table.CheckConstraint("ck_companies_icp_fit", "icp_fit IN ('a', 'b', 'c', 'unknown')");
                    table.CheckConstraint("ck_companies_industry", "industry IS NULL OR industry IN ('tourism', 'retail', 'banking_insurance', 'btl_agency', 'government_guild', 'education', 'technology', 'consumer_goods', 'other')");
                    table.CheckConstraint("ck_companies_size_range", "size_range IS NULL OR size_range IN ('1_10', '11_50', '51_200', '201_1000', '1000_plus')");
                });

            migrationBuilder.CreateTable(
                name: "lead_sources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    detail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    campaign = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lead_sources", x => x.id);
                    table.CheckConstraint("ck_lead_sources_cost", "cost >= 0");
                    table.CheckConstraint("ck_lead_sources_type", "type IN ('hunter', 'manual', 'referral', 'event', 'web_form', 'meta_ads', 'google_ads', 'agent', 'other')");
                });

            migrationBuilder.CreateTable(
                name: "outbound_webhooks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    events = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]"),
                    secret_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbound_webhooks", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sequences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sequences", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "venues",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    city = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    country = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    capacity = table.Column<int>(type: "integer", nullable: true),
                    website = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_venues", x => x.id);
                    table.CheckConstraint("ck_venues_capacity", "capacity IS NULL OR capacity > 0");
                });

            migrationBuilder.CreateTable(
                name: "sequence_steps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_id = table.Column<Guid>(type: "uuid", nullable: false),
                    step_order = table.Column<int>(type: "integer", nullable: false),
                    day_offset = table.Column<int>(type: "integer", nullable: false),
                    channel = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    template_subject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    template_body = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    ai_prompt = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sequence_steps", x => x.id);
                    table.CheckConstraint("ck_sequence_steps_channel", "channel IN ('email', 'call', 'whatsapp', 'linkedin', 'meeting', 'event', 'other')");
                    table.CheckConstraint("ck_sequence_steps_day_offset", "day_offset >= 0");
                    table.CheckConstraint("ck_sequence_steps_order", "step_order > 0");
                    table.ForeignKey(
                        name: "FK_sequence_steps_sequences_sequence_id",
                        column: x => x.sequence_id,
                        principalTable: "sequences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    edition = table.Column<int>(type: "integer", nullable: true),
                    organizer = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    website = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    country = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    city = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    venue_id = table.Column<Guid>(type: "uuid", nullable: true),
                    format = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    exhibitor_deadline = table.Column<DateOnly>(type: "date", nullable: true),
                    audience_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    sectors = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]"),
                    audience_profile = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    estimated_attendees = table.Column<int>(type: "integer", nullable: true),
                    estimated_exhibitors = table.Column<int>(type: "integer", nullable: true),
                    attendance_source = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    exhibitor_list_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    relevance_score = table.Column<int>(type: "integer", nullable: true),
                    relevance_reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    sources = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                    confidence = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    last_verified_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_by_agent = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_events", x => x.id);
                    table.CheckConstraint("ck_events_agent_sources", "created_by_type <> 'agent' OR jsonb_array_length(sources) > 0");
                    table.CheckConstraint("ck_events_audience_type", "audience_type IS NULL OR audience_type IN ('b2b', 'b2c', 'mixed')");
                    table.CheckConstraint("ck_events_category", "category IN ('trade_fair', 'congress', 'launch', 'festival', 'corporate', 'other')");
                    table.CheckConstraint("ck_events_confidence", "confidence IS NULL OR confidence IN ('high', 'medium', 'low')");
                    table.CheckConstraint("ck_events_created_by_type", "created_by_type IN ('user', 'agent', 'system')");
                    table.CheckConstraint("ck_events_dates", "start_date IS NULL OR end_date IS NULL OR end_date >= start_date");
                    table.CheckConstraint("ck_events_format", "format IN ('in_person', 'hybrid', 'virtual')");
                    table.CheckConstraint("ck_events_relevance_score", "relevance_score IS NULL OR relevance_score BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_events_status", "status IN ('detected', 'verified', 'discarded', 'past')");
                    table.ForeignKey(
                        name: "FK_events_venues_venue_id",
                        column: x => x.venue_id,
                        principalTable: "venues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "segments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    filters = table.Column<string>(type: "jsonb", nullable: false),
                    message_angle = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    lead_cap = table.Column<int>(type: "integer", nullable: true),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    sequence_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_by_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_by_agent = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_segments", x => x.id);
                    table.CheckConstraint("ck_segments_approval", "status NOT IN ('approved', 'running') OR approved_at IS NOT NULL");
                    table.CheckConstraint("ck_segments_created_by_type", "created_by_type IN ('user', 'agent', 'system')");
                    table.CheckConstraint("ck_segments_filters_version", "filters ? 'version'");
                    table.CheckConstraint("ck_segments_lead_cap", "lead_cap IS NULL OR lead_cap > 0");
                    table.CheckConstraint("ck_segments_status", "status IN ('draft', 'approved', 'running', 'paused', 'archived')");
                    table.ForeignKey(
                        name: "FK_segments_admin_users_approved_by",
                        column: x => x.approved_by,
                        principalTable: "admin_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_segments_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_segments_sequences_sequence_id",
                        column: x => x.sequence_id,
                        principalTable: "sequences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "contacts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: true),
                    first_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    last_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    job_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    department = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    seniority = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    decision_role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    email_status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    hunter_confidence = table.Column<int>(type: "integer", nullable: true),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    has_whatsapp = table.Column<bool>(type: "boolean", nullable: false),
                    whatsapp_opt_in = table.Column<bool>(type: "boolean", nullable: false),
                    whatsapp_opt_in_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    linkedin_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    lifecycle_status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    discard_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    consent_status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    consent_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    consent_source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    segment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    utm_source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    utm_medium = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    utm_campaign = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    utm_content = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    utm_term = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lead_score = table.Column<int>(type: "integer", nullable: false),
                    needs_review = table.Column<bool>(type: "boolean", nullable: false),
                    attempts_count = table.Column<int>(type: "integer", nullable: false),
                    first_contact_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    last_contact_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    last_reply_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    next_step_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    next_step_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sequence_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sequence_step = table.Column<int>(type: "integer", nullable: true),
                    tags = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]"),
                    notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contacts", x => x.id);
                    table.CheckConstraint("ck_contacts_attempts", "attempts_count >= 0");
                    table.CheckConstraint("ck_contacts_consent_status", "consent_status IN ('unknown', 'legitimate_interest', 'opted_in', 'opted_out')");
                    table.CheckConstraint("ck_contacts_decision_role", "decision_role IN ('decision_maker', 'influencer', 'operational', 'unknown')");
                    table.CheckConstraint("ck_contacts_department", "department IS NULL OR department IN ('marketing', 'communications', 'executive', 'events', 'purchasing', 'it', 'other')");
                    table.CheckConstraint("ck_contacts_discard_reason", "lifecycle_status <> 'discarded' OR discard_reason IS NOT NULL");
                    table.CheckConstraint("ck_contacts_email_status", "email_status IN ('valid', 'accept_all', 'unknown', 'invalid', 'not_verified')");
                    table.CheckConstraint("ck_contacts_hunter_confidence", "hunter_confidence IS NULL OR hunter_confidence BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_contacts_identified", "first_name IS NOT NULL OR last_name IS NOT NULL OR company_id IS NOT NULL");
                    table.CheckConstraint("ck_contacts_lifecycle_status", "lifecycle_status IN ('new', 'in_sequence', 'contacted', 'replied', 'qualified', 'opportunity', 'customer', 'unresponsive', 'discarded', 'do_not_contact')");
                    table.CheckConstraint("ck_contacts_reachable", "email IS NOT NULL OR phone IS NOT NULL");
                    table.CheckConstraint("ck_contacts_seniority", "seniority IN ('executive', 'director', 'manager', 'senior', 'junior', 'unknown')");
                    table.ForeignKey(
                        name: "FK_contacts_admin_users_owner_id",
                        column: x => x.owner_id,
                        principalTable: "admin_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_contacts_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_contacts_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_contacts_lead_sources_source_id",
                        column: x => x.source_id,
                        principalTable: "lead_sources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_contacts_segments_segment_id",
                        column: x => x.segment_id,
                        principalTable: "segments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_contacts_sequences_sequence_id",
                        column: x => x.sequence_id,
                        principalTable: "sequences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "import_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    total_rows = table.Column<int>(type: "integer", nullable: false),
                    created_count = table.Column<int>(type: "integer", nullable: false),
                    updated_count = table.Column<int>(type: "integer", nullable: false),
                    skipped_count = table.Column<int>(type: "integer", nullable: false),
                    error_count = table.Column<int>(type: "integer", nullable: false),
                    errors = table.Column<string>(type: "jsonb", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    segment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_import_batches", x => x.id);
                    table.CheckConstraint("ck_import_batches_counts", "total_rows >= 0 AND created_count >= 0 AND updated_count >= 0 AND skipped_count >= 0 AND error_count >= 0");
                    table.CheckConstraint("ck_import_batches_status", "status IN ('pending', 'processing', 'completed', 'failed')");
                    table.ForeignKey(
                        name: "FK_import_batches_admin_users_created_by",
                        column: x => x.created_by,
                        principalTable: "admin_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_import_batches_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_import_batches_lead_sources_source_id",
                        column: x => x.source_id,
                        principalTable: "lead_sources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_import_batches_segments_segment_id",
                        column: x => x.segment_id,
                        principalTable: "segments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "contact_status_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    to_status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    changed_by_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    changed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_by_agent = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contact_status_history", x => x.id);
                    table.CheckConstraint("ck_contact_status_history_changed_by_type", "changed_by_type IN ('user', 'agent', 'system')");
                    table.CheckConstraint("ck_contact_status_history_from_status", "from_status IS NULL OR from_status IN ('new', 'in_sequence', 'contacted', 'replied', 'qualified', 'opportunity', 'customer', 'unresponsive', 'discarded', 'do_not_contact')");
                    table.CheckConstraint("ck_contact_status_history_to_status", "to_status IN ('new', 'in_sequence', 'contacted', 'replied', 'qualified', 'opportunity', 'customer', 'unresponsive', 'discarded', 'do_not_contact')");
                    table.ForeignKey(
                        name: "FK_contact_status_history_admin_users_changed_by_user_id",
                        column: x => x.changed_by_user_id,
                        principalTable: "admin_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_contact_status_history_contacts_contact_id",
                        column: x => x.contact_id,
                        principalTable: "contacts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "opportunities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    service_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    estimated_value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "COP"),
                    stage = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    probability = table.Column<int>(type: "integer", nullable: true),
                    expected_close_date = table.Column<DateOnly>(type: "date", nullable: true),
                    lost_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_opportunities", x => x.id);
                    table.CheckConstraint("ck_opportunities_estimated_value", "estimated_value IS NULL OR estimated_value >= 0");
                    table.CheckConstraint("ck_opportunities_probability", "probability IS NULL OR probability BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_opportunities_service_type", "service_type IS NULL OR service_type IN ('interactive_screen', 'kiosk', 'brand_game', 'robot', 'custom_software', 'other')");
                    table.CheckConstraint("ck_opportunities_stage", "stage IN ('meeting', 'proposal_sent', 'negotiation', 'won', 'lost')");
                    table.ForeignKey(
                        name: "FK_opportunities_admin_users_owner_id",
                        column: x => x.owner_id,
                        principalTable: "admin_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_opportunities_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_opportunities_contacts_contact_id",
                        column: x => x.contact_id,
                        principalTable: "contacts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_opportunities_events_event_id",
                        column: x => x.event_id,
                        principalTable: "events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "interactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    channel = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    direction = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    subject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    content = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    external_message_id = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_by_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_by_agent = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_interactions", x => x.id);
                    table.CheckConstraint("ck_interactions_channel", "channel IN ('email', 'call', 'whatsapp', 'linkedin', 'meeting', 'event', 'other')");
                    table.CheckConstraint("ck_interactions_created_by_type", "created_by_type IN ('user', 'agent', 'system')");
                    table.CheckConstraint("ck_interactions_direction", "direction IN ('outbound', 'inbound')");
                    table.CheckConstraint("ck_interactions_outcome", "outcome IN ('sent', 'no_answer', 'bounced', 'replied_positive', 'replied_neutral', 'replied_negative', 'unsubscribe_request', 'meeting_booked', 'other')");
                    table.ForeignKey(
                        name: "FK_interactions_admin_users_user_id",
                        column: x => x.user_id,
                        principalTable: "admin_users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_interactions_contacts_contact_id",
                        column: x => x.contact_id,
                        principalTable: "contacts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_interactions_opportunities_opportunity_id",
                        column: x => x.opportunity_id,
                        principalTable: "opportunities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_project_requests_contact_id",
                table: "project_requests",
                column: "contact_id");

            migrationBuilder.CreateIndex(
                name: "ux_api_clients_key_hash",
                table: "api_clients",
                column: "key_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_api_clients_name",
                table: "api_clients",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_companies_name",
                table: "companies",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "ux_companies_domain",
                table: "companies",
                column: "domain",
                unique: true,
                filter: "domain IS NOT NULL AND deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_contact_status_history_changed_by_user_id",
                table: "contact_status_history",
                column: "changed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_contact_status_history_contact_changed_at",
                table: "contact_status_history",
                columns: new[] { "contact_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_contacts_company_id",
                table: "contacts",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_event_id",
                table: "contacts",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_lifecycle_status",
                table: "contacts",
                column: "lifecycle_status");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_next_step_at",
                table: "contacts",
                column: "next_step_at");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_owner_id",
                table: "contacts",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_phone",
                table: "contacts",
                column: "phone");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_segment_id",
                table: "contacts",
                column: "segment_id");

            migrationBuilder.CreateIndex(
                name: "IX_contacts_sequence_id",
                table: "contacts",
                column: "sequence_id");

            migrationBuilder.CreateIndex(
                name: "ix_contacts_source_id",
                table: "contacts",
                column: "source_id");

            migrationBuilder.CreateIndex(
                name: "ux_contacts_email",
                table: "contacts",
                column: "email",
                unique: true,
                filter: "email IS NOT NULL AND deleted_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_events_status_start_date",
                table: "events",
                columns: new[] { "status", "start_date" });

            migrationBuilder.CreateIndex(
                name: "IX_events_venue_id",
                table: "events",
                column: "venue_id");

            migrationBuilder.CreateIndex(
                name: "ux_events_name_edition_city",
                table: "events",
                columns: new[] { "normalized_name", "edition", "city" },
                unique: true,
                filter: "deleted_at IS NULL")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_import_batches_created_at",
                table: "import_batches",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_import_batches_created_by",
                table: "import_batches",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_import_batches_event_id",
                table: "import_batches",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "IX_import_batches_segment_id",
                table: "import_batches",
                column: "segment_id");

            migrationBuilder.CreateIndex(
                name: "IX_import_batches_source_id",
                table: "import_batches",
                column: "source_id");

            migrationBuilder.CreateIndex(
                name: "ix_interactions_contact_occurred_at",
                table: "interactions",
                columns: new[] { "contact_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_interactions_opportunity_id",
                table: "interactions",
                column: "opportunity_id");

            migrationBuilder.CreateIndex(
                name: "IX_interactions_user_id",
                table: "interactions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_interactions_channel_external_message_id",
                table: "interactions",
                columns: new[] { "channel", "external_message_id" },
                unique: true,
                filter: "external_message_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_lead_sources_name",
                table: "lead_sources",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_opportunities_company_id",
                table: "opportunities",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "ix_opportunities_contact_id",
                table: "opportunities",
                column: "contact_id");

            migrationBuilder.CreateIndex(
                name: "IX_opportunities_event_id",
                table: "opportunities",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "ix_opportunities_owner_id",
                table: "opportunities",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_opportunities_stage",
                table: "opportunities",
                column: "stage");

            migrationBuilder.CreateIndex(
                name: "IX_segments_approved_by",
                table: "segments",
                column: "approved_by");

            migrationBuilder.CreateIndex(
                name: "IX_segments_event_id",
                table: "segments",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "ix_segments_filters",
                table: "segments",
                column: "filters")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_segments_sequence_id",
                table: "segments",
                column: "sequence_id");

            migrationBuilder.CreateIndex(
                name: "ix_segments_status",
                table: "segments",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_sequence_steps_sequence_order",
                table: "sequence_steps",
                columns: new[] { "sequence_id", "step_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_venues_name_city",
                table: "venues",
                columns: new[] { "normalized_name", "city" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddForeignKey(
                name: "FK_project_requests_contacts_contact_id",
                table: "project_requests",
                column: "contact_id",
                principalTable: "contacts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            // Datos base necesarios en todos los ambientes (idempotente: no pisa nada existente).
            migrationBuilder.Sql("""
                INSERT INTO lead_sources (id, type, name, detail, cost, created_at, updated_at) VALUES
                  ('71000000-0000-4000-8000-000000000001', 'manual',   'Manual',              'Registro manual en el CRM', 0, now(), now()),
                  ('71000000-0000-4000-8000-000000000002', 'hunter',   'Hunter – carga CSV',  'Importación de CSV exportado de Hunter', 0, now(), now()),
                  ('71000000-0000-4000-8000-000000000003', 'referral', 'Referido',            NULL, 0, now(), now()),
                  ('71000000-0000-4000-8000-000000000004', 'web_form', 'Formulario web',      'Solicitudes de propuesta del sitio', 0, now(), now())
                ON CONFLICT (name) DO NOTHING;
                INSERT INTO roles (id, name) VALUES ('70000000-0000-4000-8000-000000000004', 'Comercial') ON CONFLICT (name) DO NOTHING;
                """);

            // RLS restrictivo: el CRM accede solo por la API en C# (rol dueño de las tablas, que no queda sujeto a RLS).
            // Sin políticas, las claves anon/authenticated de Supabase no pueden leer ni escribir estas tablas.
            migrationBuilder.Sql("""
                DO $$
                DECLARE t text;
                BEGIN
                  FOREACH t IN ARRAY ARRAY['companies','contacts','interactions','opportunities','lead_sources','events','venues','segments','sequences','sequence_steps','contact_status_history','import_batches','api_clients','outbound_webhooks'] LOOP
                    EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', t);
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon') THEN EXECUTE format('REVOKE ALL ON TABLE %I FROM anon', t); END IF;
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN EXECUTE format('REVOKE ALL ON TABLE %I FROM authenticated', t); END IF;
                  END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM roles WHERE name = 'Comercial' AND NOT EXISTS (SELECT 1 FROM admin_user_roles ur WHERE ur.role_id = roles.id);");
            migrationBuilder.DropForeignKey(
                name: "FK_project_requests_contacts_contact_id",
                table: "project_requests");

            migrationBuilder.DropTable(
                name: "api_clients");

            migrationBuilder.DropTable(
                name: "contact_status_history");

            migrationBuilder.DropTable(
                name: "import_batches");

            migrationBuilder.DropTable(
                name: "interactions");

            migrationBuilder.DropTable(
                name: "outbound_webhooks");

            migrationBuilder.DropTable(
                name: "sequence_steps");

            migrationBuilder.DropTable(
                name: "opportunities");

            migrationBuilder.DropTable(
                name: "contacts");

            migrationBuilder.DropTable(
                name: "companies");

            migrationBuilder.DropTable(
                name: "lead_sources");

            migrationBuilder.DropTable(
                name: "segments");

            migrationBuilder.DropTable(
                name: "events");

            migrationBuilder.DropTable(
                name: "sequences");

            migrationBuilder.DropTable(
                name: "venues");

            migrationBuilder.DropIndex(
                name: "ix_project_requests_contact_id",
                table: "project_requests");

            migrationBuilder.DropColumn(
                name: "contact_id",
                table: "project_requests");
        }
    }
}
