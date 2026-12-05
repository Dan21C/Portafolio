-- Leads fase 5: eventos, sedes y registro de correos enviados (migración EF 20261205031722_LeadsEventsVenuesEmailLog).
-- Generado con: dotnet ef migrations script 20261204172540_ContactMarketingConsent LeadsEventsVenuesEmailLog --idempotent
-- Idempotente y en una sola transacción. NO crea tablas; las tablas tocadas ya tienen RLS y lo conservan.
--
-- Qué hace:
--   venues        + address, notes (admiten nulos)
--   events        + impact (low/medium/high, nulo permitido), notes
--   interactions  + campaign, sender, event_id (FK a events, ON DELETE SET NULL), in_reply_to_id (FK a interactions, ON DELETE SET NULL)
--                 + 3 índices (contacto+campaña+fecha para la regla de 72 h, evento, respuesta)
--   events.status: cambia la lista de valores permitidos.
--
-- ⚠ ÚNICO CAMBIO SOBRE DATOS EXISTENTES: traduce events.status al catálogo nuevo:
--     detected -> prospect, verified -> prospect, past -> closed, discarded -> discarded
--   Revisa antes cuántas filas cambia:  SELECT status, count(*) FROM events GROUP BY status;
--
-- No hay DROP de tablas ni columnas, ni DELETE.

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE events DROP CONSTRAINT ck_events_status;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    UPDATE events SET status = CASE status WHEN 'past' THEN 'closed' WHEN 'discarded' THEN 'discarded' ELSE 'prospect' END WHERE status NOT IN ('prospect', 'in_campaign', 'closed', 'discarded');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE venues ADD address character varying(300);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE venues ADD notes character varying(4000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE interactions ADD campaign character varying(200);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE interactions ADD event_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE interactions ADD in_reply_to_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE interactions ADD sender character varying(320);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE events ADD impact character varying(40);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE events ADD notes character varying(4000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    CREATE INDEX ix_interactions_contact_campaign_occurred_at ON interactions (contact_id, campaign, occurred_at) WHERE campaign IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    CREATE INDEX ix_interactions_event_id ON interactions (event_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    CREATE INDEX ix_interactions_in_reply_to_id ON interactions (in_reply_to_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE events ADD CONSTRAINT ck_events_impact CHECK (impact IS NULL OR impact IN ('low', 'medium', 'high'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE events ADD CONSTRAINT ck_events_status CHECK (status IN ('prospect', 'in_campaign', 'closed', 'discarded'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE interactions ADD CONSTRAINT "FK_interactions_events_event_id" FOREIGN KEY (event_id) REFERENCES events (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    ALTER TABLE interactions ADD CONSTRAINT "FK_interactions_interactions_in_reply_to_id" FOREIGN KEY (in_reply_to_id) REFERENCES interactions (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261205031722_LeadsEventsVenuesEmailLog') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261205031722_LeadsEventsVenuesEmailLog', '10.0.4');
    END IF;
END $EF$;
COMMIT;

