-- ADVERTENCIA: SOLO PARA EMERGENCIAS. BORRA TODAS LAS TABLAS Y DATOS DEL MODULO DE LEADS
-- (contactos, empresas, interacciones, importaciones) y la columna project_requests.contact_id.
-- No hace falta para volver a la version anterior del API: el esquema nuevo es compatible con ella.
-- Antes de correrlo: pg_dump de las tablas de leads. Ver docs/despliegue-leads-fases-1-4.md.

START TRANSACTION;
ALTER TABLE contacts DROP COLUMN marketing_consent;

ALTER TABLE contacts DROP COLUMN marketing_consent_at;

DELETE FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261204172540_ContactMarketingConsent';

COMMIT;

START TRANSACTION;
DELETE FROM roles WHERE name = 'Comercial' AND NOT EXISTS (SELECT 1 FROM admin_user_roles ur WHERE ur.role_id = roles.id);

ALTER TABLE project_requests DROP CONSTRAINT "FK_project_requests_contacts_contact_id";

DROP TABLE api_clients;

DROP TABLE contact_status_history;

DROP TABLE import_batches;

DROP TABLE interactions;

DROP TABLE outbound_webhooks;

DROP TABLE sequence_steps;

DROP TABLE opportunities;

DROP TABLE contacts;

DROP TABLE companies;

DROP TABLE lead_sources;

DROP TABLE segments;

DROP TABLE events;

DROP TABLE sequences;

DROP TABLE venues;

DROP INDEX ix_project_requests_contact_id;

ALTER TABLE project_requests DROP COLUMN contact_id;

DELETE FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261204140100_LeadsProspectingModule';

COMMIT;

