START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    ALTER TABLE project_requests ADD contact_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE api_clients (
        id uuid NOT NULL,
        name character varying(120) NOT NULL,
        key_hash character varying(128) NOT NULL,
        key_prefix character varying(16) NOT NULL,
        scopes text[] NOT NULL DEFAULT ('{}'::text[]),
        is_active boolean NOT NULL,
        last_used_at timestamptz,
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        CONSTRAINT "PK_api_clients" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE companies (
        id uuid NOT NULL,
        name character varying(200) NOT NULL,
        legal_name character varying(250),
        tax_id character varying(40),
        domain character varying(253),
        industry character varying(40),
        size_range character varying(40),
        country character varying(80),
        state character varying(120),
        city character varying(120),
        website character varying(500),
        linkedin_url character varying(500),
        icp_fit character varying(40) NOT NULL,
        technologies text[] NOT NULL DEFAULT ('{}'::text[]),
        notes character varying(4000),
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        deleted_at timestamptz,
        CONSTRAINT "PK_companies" PRIMARY KEY (id),
        CONSTRAINT ck_companies_icp_fit CHECK (icp_fit IN ('a', 'b', 'c', 'unknown')),
        CONSTRAINT ck_companies_industry CHECK (industry IS NULL OR industry IN ('tourism', 'retail', 'banking_insurance', 'btl_agency', 'government_guild', 'education', 'technology', 'consumer_goods', 'other')),
        CONSTRAINT ck_companies_size_range CHECK (size_range IS NULL OR size_range IN ('1_10', '11_50', '51_200', '201_1000', '1000_plus'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE lead_sources (
        id uuid NOT NULL,
        type character varying(40) NOT NULL,
        name character varying(150) NOT NULL,
        detail character varying(500),
        campaign character varying(200),
        cost numeric(18,2) NOT NULL DEFAULT 0.0,
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        CONSTRAINT "PK_lead_sources" PRIMARY KEY (id),
        CONSTRAINT ck_lead_sources_cost CHECK (cost >= 0),
        CONSTRAINT ck_lead_sources_type CHECK (type IN ('hunter', 'manual', 'referral', 'event', 'web_form', 'meta_ads', 'google_ads', 'agent', 'other'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE outbound_webhooks (
        id uuid NOT NULL,
        url character varying(1000) NOT NULL,
        events text[] NOT NULL DEFAULT ('{}'::text[]),
        secret_hash character varying(128) NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        CONSTRAINT "PK_outbound_webhooks" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE sequences (
        id uuid NOT NULL,
        name character varying(200) NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        deleted_at timestamptz,
        CONSTRAINT "PK_sequences" PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE venues (
        id uuid NOT NULL,
        name character varying(250) NOT NULL,
        normalized_name character varying(250) NOT NULL,
        city character varying(120),
        country character varying(80),
        capacity integer,
        website character varying(500),
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        CONSTRAINT "PK_venues" PRIMARY KEY (id),
        CONSTRAINT ck_venues_capacity CHECK (capacity IS NULL OR capacity > 0)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE sequence_steps (
        id uuid NOT NULL,
        sequence_id uuid NOT NULL,
        step_order integer NOT NULL,
        day_offset integer NOT NULL,
        channel character varying(40) NOT NULL,
        template_subject character varying(500),
        template_body character varying(20000),
        ai_prompt character varying(8000),
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        CONSTRAINT "PK_sequence_steps" PRIMARY KEY (id),
        CONSTRAINT ck_sequence_steps_channel CHECK (channel IN ('email', 'call', 'whatsapp', 'linkedin', 'meeting', 'event', 'other')),
        CONSTRAINT ck_sequence_steps_day_offset CHECK (day_offset >= 0),
        CONSTRAINT ck_sequence_steps_order CHECK (step_order > 0),
        CONSTRAINT "FK_sequence_steps_sequences_sequence_id" FOREIGN KEY (sequence_id) REFERENCES sequences (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE events (
        id uuid NOT NULL,
        name character varying(250) NOT NULL,
        normalized_name character varying(250) NOT NULL,
        edition integer,
        organizer character varying(250),
        website character varying(500),
        category character varying(40) NOT NULL,
        country character varying(80),
        city character varying(120),
        venue_id uuid,
        format character varying(40) NOT NULL,
        start_date date,
        end_date date,
        exhibitor_deadline date,
        audience_type character varying(40),
        sectors text[] NOT NULL DEFAULT ('{}'::text[]),
        audience_profile character varying(2000),
        estimated_attendees integer,
        estimated_exhibitors integer,
        attendance_source character varying(500),
        exhibitor_list_url character varying(500),
        relevance_score integer,
        relevance_reason character varying(2000),
        sources jsonb NOT NULL DEFAULT ('[]'::jsonb),
        confidence character varying(40),
        status character varying(40) NOT NULL,
        last_verified_at timestamptz,
        created_by_type character varying(40) NOT NULL,
        created_by_agent character varying(120),
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        deleted_at timestamptz,
        CONSTRAINT "PK_events" PRIMARY KEY (id),
        CONSTRAINT ck_events_agent_sources CHECK (created_by_type <> 'agent' OR jsonb_array_length(sources) > 0),
        CONSTRAINT ck_events_audience_type CHECK (audience_type IS NULL OR audience_type IN ('b2b', 'b2c', 'mixed')),
        CONSTRAINT ck_events_category CHECK (category IN ('trade_fair', 'congress', 'launch', 'festival', 'corporate', 'other')),
        CONSTRAINT ck_events_confidence CHECK (confidence IS NULL OR confidence IN ('high', 'medium', 'low')),
        CONSTRAINT ck_events_created_by_type CHECK (created_by_type IN ('user', 'agent', 'system')),
        CONSTRAINT ck_events_dates CHECK (start_date IS NULL OR end_date IS NULL OR end_date >= start_date),
        CONSTRAINT ck_events_format CHECK (format IN ('in_person', 'hybrid', 'virtual')),
        CONSTRAINT ck_events_relevance_score CHECK (relevance_score IS NULL OR relevance_score BETWEEN 1 AND 5),
        CONSTRAINT ck_events_status CHECK (status IN ('detected', 'verified', 'discarded', 'past')),
        CONSTRAINT "FK_events_venues_venue_id" FOREIGN KEY (venue_id) REFERENCES venues (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE segments (
        id uuid NOT NULL,
        name character varying(200) NOT NULL,
        event_id uuid,
        status character varying(40) NOT NULL,
        filters jsonb NOT NULL,
        message_angle character varying(4000),
        lead_cap integer,
        priority integer NOT NULL,
        sequence_id uuid,
        approved_by uuid,
        approved_at timestamptz,
        created_by_type character varying(40) NOT NULL,
        created_by_agent character varying(120),
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        deleted_at timestamptz,
        CONSTRAINT "PK_segments" PRIMARY KEY (id),
        CONSTRAINT ck_segments_approval CHECK (status NOT IN ('approved', 'running') OR approved_at IS NOT NULL),
        CONSTRAINT ck_segments_created_by_type CHECK (created_by_type IN ('user', 'agent', 'system')),
        CONSTRAINT ck_segments_filters_version CHECK (filters ? 'version'),
        CONSTRAINT ck_segments_lead_cap CHECK (lead_cap IS NULL OR lead_cap > 0),
        CONSTRAINT ck_segments_status CHECK (status IN ('draft', 'approved', 'running', 'paused', 'archived')),
        CONSTRAINT "FK_segments_admin_users_approved_by" FOREIGN KEY (approved_by) REFERENCES admin_users (id) ON DELETE SET NULL,
        CONSTRAINT "FK_segments_events_event_id" FOREIGN KEY (event_id) REFERENCES events (id) ON DELETE SET NULL,
        CONSTRAINT "FK_segments_sequences_sequence_id" FOREIGN KEY (sequence_id) REFERENCES sequences (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE contacts (
        id uuid NOT NULL,
        company_id uuid,
        first_name character varying(120),
        last_name character varying(120),
        job_title character varying(200),
        department character varying(40),
        seniority character varying(40) NOT NULL,
        decision_role character varying(40) NOT NULL,
        email character varying(320),
        email_status character varying(40) NOT NULL,
        hunter_confidence integer,
        phone character varying(32),
        has_whatsapp boolean NOT NULL,
        whatsapp_opt_in boolean NOT NULL,
        whatsapp_opt_in_at timestamptz,
        linkedin_url character varying(500),
        lifecycle_status character varying(40) NOT NULL,
        discard_reason character varying(500),
        consent_status character varying(40) NOT NULL,
        consent_at timestamptz,
        consent_source character varying(200),
        source_id uuid,
        segment_id uuid,
        event_id uuid,
        utm_source character varying(200),
        utm_medium character varying(200),
        utm_campaign character varying(200),
        utm_content character varying(200),
        utm_term character varying(200),
        owner_id uuid,
        lead_score integer NOT NULL,
        needs_review boolean NOT NULL,
        attempts_count integer NOT NULL,
        first_contact_at timestamptz,
        last_contact_at timestamptz,
        last_reply_at timestamptz,
        next_step_at timestamptz,
        next_step_note character varying(500),
        sequence_id uuid,
        sequence_step integer,
        tags text[] NOT NULL DEFAULT ('{}'::text[]),
        notes character varying(4000),
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        deleted_at timestamptz,
        CONSTRAINT "PK_contacts" PRIMARY KEY (id),
        CONSTRAINT ck_contacts_attempts CHECK (attempts_count >= 0),
        CONSTRAINT ck_contacts_consent_status CHECK (consent_status IN ('unknown', 'legitimate_interest', 'opted_in', 'opted_out')),
        CONSTRAINT ck_contacts_decision_role CHECK (decision_role IN ('decision_maker', 'influencer', 'operational', 'unknown')),
        CONSTRAINT ck_contacts_department CHECK (department IS NULL OR department IN ('marketing', 'communications', 'executive', 'events', 'purchasing', 'it', 'other')),
        CONSTRAINT ck_contacts_discard_reason CHECK (lifecycle_status <> 'discarded' OR discard_reason IS NOT NULL),
        CONSTRAINT ck_contacts_email_status CHECK (email_status IN ('valid', 'accept_all', 'unknown', 'invalid', 'not_verified')),
        CONSTRAINT ck_contacts_hunter_confidence CHECK (hunter_confidence IS NULL OR hunter_confidence BETWEEN 0 AND 100),
        CONSTRAINT ck_contacts_identified CHECK (first_name IS NOT NULL OR last_name IS NOT NULL OR company_id IS NOT NULL),
        CONSTRAINT ck_contacts_lifecycle_status CHECK (lifecycle_status IN ('new', 'in_sequence', 'contacted', 'replied', 'qualified', 'opportunity', 'customer', 'unresponsive', 'discarded', 'do_not_contact')),
        CONSTRAINT ck_contacts_reachable CHECK (email IS NOT NULL OR phone IS NOT NULL),
        CONSTRAINT ck_contacts_seniority CHECK (seniority IN ('executive', 'director', 'manager', 'senior', 'junior', 'unknown')),
        CONSTRAINT "FK_contacts_admin_users_owner_id" FOREIGN KEY (owner_id) REFERENCES admin_users (id) ON DELETE SET NULL,
        CONSTRAINT "FK_contacts_companies_company_id" FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE SET NULL,
        CONSTRAINT "FK_contacts_events_event_id" FOREIGN KEY (event_id) REFERENCES events (id) ON DELETE SET NULL,
        CONSTRAINT "FK_contacts_lead_sources_source_id" FOREIGN KEY (source_id) REFERENCES lead_sources (id) ON DELETE RESTRICT,
        CONSTRAINT "FK_contacts_segments_segment_id" FOREIGN KEY (segment_id) REFERENCES segments (id) ON DELETE SET NULL,
        CONSTRAINT "FK_contacts_sequences_sequence_id" FOREIGN KEY (sequence_id) REFERENCES sequences (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE import_batches (
        id uuid NOT NULL,
        source_id uuid NOT NULL,
        file_name character varying(260) NOT NULL,
        status character varying(40) NOT NULL,
        total_rows integer NOT NULL,
        created_count integer NOT NULL,
        updated_count integer NOT NULL,
        skipped_count integer NOT NULL,
        error_count integer NOT NULL,
        errors jsonb NOT NULL,
        created_by uuid,
        segment_id uuid,
        event_id uuid,
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        CONSTRAINT "PK_import_batches" PRIMARY KEY (id),
        CONSTRAINT ck_import_batches_counts CHECK (total_rows >= 0 AND created_count >= 0 AND updated_count >= 0 AND skipped_count >= 0 AND error_count >= 0),
        CONSTRAINT ck_import_batches_status CHECK (status IN ('pending', 'processing', 'completed', 'failed')),
        CONSTRAINT "FK_import_batches_admin_users_created_by" FOREIGN KEY (created_by) REFERENCES admin_users (id) ON DELETE SET NULL,
        CONSTRAINT "FK_import_batches_events_event_id" FOREIGN KEY (event_id) REFERENCES events (id) ON DELETE SET NULL,
        CONSTRAINT "FK_import_batches_lead_sources_source_id" FOREIGN KEY (source_id) REFERENCES lead_sources (id) ON DELETE RESTRICT,
        CONSTRAINT "FK_import_batches_segments_segment_id" FOREIGN KEY (segment_id) REFERENCES segments (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE contact_status_history (
        id uuid NOT NULL,
        contact_id uuid NOT NULL,
        from_status character varying(40),
        to_status character varying(40) NOT NULL,
        reason character varying(500),
        changed_by_type character varying(40) NOT NULL,
        changed_by_user_id uuid,
        changed_by_agent character varying(120),
        changed_at timestamptz NOT NULL,
        CONSTRAINT "PK_contact_status_history" PRIMARY KEY (id),
        CONSTRAINT ck_contact_status_history_changed_by_type CHECK (changed_by_type IN ('user', 'agent', 'system')),
        CONSTRAINT ck_contact_status_history_from_status CHECK (from_status IS NULL OR from_status IN ('new', 'in_sequence', 'contacted', 'replied', 'qualified', 'opportunity', 'customer', 'unresponsive', 'discarded', 'do_not_contact')),
        CONSTRAINT ck_contact_status_history_to_status CHECK (to_status IN ('new', 'in_sequence', 'contacted', 'replied', 'qualified', 'opportunity', 'customer', 'unresponsive', 'discarded', 'do_not_contact')),
        CONSTRAINT "FK_contact_status_history_admin_users_changed_by_user_id" FOREIGN KEY (changed_by_user_id) REFERENCES admin_users (id) ON DELETE SET NULL,
        CONSTRAINT "FK_contact_status_history_contacts_contact_id" FOREIGN KEY (contact_id) REFERENCES contacts (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE opportunities (
        id uuid NOT NULL,
        company_id uuid,
        contact_id uuid,
        owner_id uuid,
        title character varying(250) NOT NULL,
        service_type character varying(40),
        estimated_value numeric(18,2),
        currency character varying(3) NOT NULL DEFAULT 'COP',
        stage character varying(40) NOT NULL,
        probability integer,
        expected_close_date date,
        lost_reason character varying(500),
        event_id uuid,
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        deleted_at timestamptz,
        CONSTRAINT "PK_opportunities" PRIMARY KEY (id),
        CONSTRAINT ck_opportunities_estimated_value CHECK (estimated_value IS NULL OR estimated_value >= 0),
        CONSTRAINT ck_opportunities_probability CHECK (probability IS NULL OR probability BETWEEN 0 AND 100),
        CONSTRAINT ck_opportunities_service_type CHECK (service_type IS NULL OR service_type IN ('interactive_screen', 'kiosk', 'brand_game', 'robot', 'custom_software', 'other')),
        CONSTRAINT ck_opportunities_stage CHECK (stage IN ('meeting', 'proposal_sent', 'negotiation', 'won', 'lost')),
        CONSTRAINT "FK_opportunities_admin_users_owner_id" FOREIGN KEY (owner_id) REFERENCES admin_users (id) ON DELETE SET NULL,
        CONSTRAINT "FK_opportunities_companies_company_id" FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE SET NULL,
        CONSTRAINT "FK_opportunities_contacts_contact_id" FOREIGN KEY (contact_id) REFERENCES contacts (id) ON DELETE SET NULL,
        CONSTRAINT "FK_opportunities_events_event_id" FOREIGN KEY (event_id) REFERENCES events (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE TABLE interactions (
        id uuid NOT NULL,
        contact_id uuid NOT NULL,
        opportunity_id uuid,
        user_id uuid,
        channel character varying(40) NOT NULL,
        direction character varying(40) NOT NULL,
        outcome character varying(40) NOT NULL,
        subject character varying(500),
        content character varying(20000),
        occurred_at timestamptz NOT NULL,
        external_message_id character varying(300),
        created_by_type character varying(40) NOT NULL,
        created_by_agent character varying(120),
        created_at timestamptz NOT NULL,
        updated_at timestamptz NOT NULL,
        CONSTRAINT "PK_interactions" PRIMARY KEY (id),
        CONSTRAINT ck_interactions_channel CHECK (channel IN ('email', 'call', 'whatsapp', 'linkedin', 'meeting', 'event', 'other')),
        CONSTRAINT ck_interactions_created_by_type CHECK (created_by_type IN ('user', 'agent', 'system')),
        CONSTRAINT ck_interactions_direction CHECK (direction IN ('outbound', 'inbound')),
        CONSTRAINT ck_interactions_outcome CHECK (outcome IN ('sent', 'no_answer', 'bounced', 'replied_positive', 'replied_neutral', 'replied_negative', 'unsubscribe_request', 'meeting_booked', 'other')),
        CONSTRAINT "FK_interactions_admin_users_user_id" FOREIGN KEY (user_id) REFERENCES admin_users (id) ON DELETE SET NULL,
        CONSTRAINT "FK_interactions_contacts_contact_id" FOREIGN KEY (contact_id) REFERENCES contacts (id) ON DELETE CASCADE,
        CONSTRAINT "FK_interactions_opportunities_opportunity_id" FOREIGN KEY (opportunity_id) REFERENCES opportunities (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_project_requests_contact_id ON project_requests (contact_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_api_clients_key_hash ON api_clients (key_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_api_clients_name ON api_clients (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_companies_name ON companies (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_companies_domain ON companies (domain) WHERE domain IS NOT NULL AND deleted_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_contact_status_history_changed_by_user_id" ON contact_status_history (changed_by_user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contact_status_history_contact_changed_at ON contact_status_history (contact_id, changed_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_company_id ON contacts (company_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_event_id ON contacts (event_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_lifecycle_status ON contacts (lifecycle_status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_next_step_at ON contacts (next_step_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_owner_id ON contacts (owner_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_phone ON contacts (phone);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_segment_id ON contacts (segment_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_contacts_sequence_id" ON contacts (sequence_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_contacts_source_id ON contacts (source_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_contacts_email ON contacts (email) WHERE email IS NOT NULL AND deleted_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_events_status_start_date ON events (status, start_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_events_venue_id" ON events (venue_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_events_name_edition_city ON events (normalized_name, edition, city) NULLS NOT DISTINCT WHERE deleted_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_import_batches_created_at ON import_batches (created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_import_batches_created_by" ON import_batches (created_by);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_import_batches_event_id" ON import_batches (event_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_import_batches_segment_id" ON import_batches (segment_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_import_batches_source_id" ON import_batches (source_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_interactions_contact_occurred_at ON interactions (contact_id, occurred_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_interactions_opportunity_id ON interactions (opportunity_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_interactions_user_id" ON interactions (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_interactions_channel_external_message_id ON interactions (channel, external_message_id) WHERE external_message_id IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_lead_sources_name ON lead_sources (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_opportunities_company_id ON opportunities (company_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_opportunities_contact_id ON opportunities (contact_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_opportunities_event_id" ON opportunities (event_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_opportunities_owner_id ON opportunities (owner_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_opportunities_stage ON opportunities (stage);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_segments_approved_by" ON segments (approved_by);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_segments_event_id" ON segments (event_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_segments_filters ON segments USING gin (filters);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX "IX_segments_sequence_id" ON segments (sequence_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE INDEX ix_segments_status ON segments (status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_sequence_steps_sequence_order ON sequence_steps (sequence_id, step_order);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    CREATE UNIQUE INDEX ux_venues_name_city ON venues (normalized_name, city) NULLS NOT DISTINCT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    ALTER TABLE project_requests ADD CONSTRAINT "FK_project_requests_contacts_contact_id" FOREIGN KEY (contact_id) REFERENCES contacts (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    INSERT INTO lead_sources (id, type, name, detail, cost, created_at, updated_at) VALUES
      ('71000000-0000-4000-8000-000000000001', 'manual',   'Manual',              'Registro manual en el CRM', 0, now(), now()),
      ('71000000-0000-4000-8000-000000000002', 'hunter',   'Hunter – carga CSV',  'Importación de CSV exportado de Hunter', 0, now(), now()),
      ('71000000-0000-4000-8000-000000000003', 'referral', 'Referido',            NULL, 0, now(), now()),
      ('71000000-0000-4000-8000-000000000004', 'web_form', 'Formulario web',      'Solicitudes de propuesta del sitio', 0, now(), now())
    ON CONFLICT (name) DO NOTHING;
    INSERT INTO roles (id, name) VALUES ('70000000-0000-4000-8000-000000000004', 'Comercial') ON CONFLICT (name) DO NOTHING;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    DO $$
    DECLARE t text;
    BEGIN
      FOREACH t IN ARRAY ARRAY['companies','contacts','interactions','opportunities','lead_sources','events','venues','segments','sequences','sequence_steps','contact_status_history','import_batches','api_clients','outbound_webhooks'] LOOP
        EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', t);
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon') THEN EXECUTE format('REVOKE ALL ON TABLE %I FROM anon', t); END IF;
        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN EXECUTE format('REVOKE ALL ON TABLE %I FROM authenticated', t); END IF;
      END LOOP;
    END $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204140100_LeadsProspectingModule') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261204140100_LeadsProspectingModule', '10.0.4');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204172540_ContactMarketingConsent') THEN
    ALTER TABLE contacts ADD marketing_consent boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204172540_ContactMarketingConsent') THEN
    ALTER TABLE contacts ADD marketing_consent_at timestamptz;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204172540_ContactMarketingConsent') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261204172540_ContactMarketingConsent', '10.0.4');
    END IF;
END $EF$;
COMMIT;

