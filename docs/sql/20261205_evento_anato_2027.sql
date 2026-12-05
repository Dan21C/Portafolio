-- Carga el evento ANATO 2027 (Corferias, Bogotá, 24–26 feb 2027, turismo) y le asocia los leads ya importados.
-- REQUIERE la migración de la fase 5 (20261205_leads_fase5_eventos_sedes_correos.sql) aplicada antes.
-- Idempotente: se puede correr varias veces; no duplica la sede ni el evento y solo asocia contactos sin evento.
--
-- Cómo correrlo:
--   1. Corre SOLO el PASO 1 (lectura) y revisa los números.
--   2. Si el criterio A da 24, corre el script completo. Si da otro número, NO lo corras: avísame con la salida del PASO 1.

-- =====================================================================================
-- PASO 1 — Previsualización (solo lectura)
-- =====================================================================================
-- Criterio A (el que usa el PASO 3): contactos importados cuya fila traía un evento que no existía.
-- El importador guarda ese aviso en import_batches.errors: {"row":..,"email":..,"result":"warning","reason":"No existe el evento \"ANATO 2027\"..."}
WITH avisos AS (
    SELECT DISTINCT lower(i->>'email') AS email
    FROM import_batches b, jsonb_array_elements(b.errors) i
    WHERE i->>'result' = 'warning' AND i->>'reason' ILIKE 'No existe el evento%anato%'
)
SELECT 'A: aviso de evento ANATO en la importación' AS criterio, count(*) AS contactos
FROM contacts c JOIN avisos a ON a.email = c.email
WHERE c.deleted_at IS NULL AND c.event_id IS NULL
UNION ALL
SELECT 'B: notas que mencionan ANATO', count(*) FROM contacts c WHERE c.deleted_at IS NULL AND c.event_id IS NULL AND c.notes ILIKE '%anato%'
UNION ALL
SELECT 'C: todos los contactos sin evento', count(*) FROM contacts c WHERE c.deleted_at IS NULL AND c.event_id IS NULL
UNION ALL
SELECT 'Ya asociados a ANATO 2027', count(*) FROM contacts c JOIN events e ON e.id = c.event_id WHERE c.deleted_at IS NULL AND e.normalized_name = 'anato' AND e.edition = 2027;

-- =====================================================================================
-- PASO 2 — Sede y evento (idempotente)
-- =====================================================================================
BEGIN;

INSERT INTO venues (id, name, normalized_name, city, country, website, created_at, updated_at)
SELECT gen_random_uuid(), 'Corferias', 'corferias', 'Bogotá', 'CO', 'https://corferias.com', now(), now()
WHERE NOT EXISTS (SELECT 1 FROM venues WHERE normalized_name = 'corferias' AND lower(city) = 'bogotá');

INSERT INTO events (id, name, normalized_name, edition, organizer, website, category, country, city, venue_id, format,
                    start_date, end_date, sectors, status, impact, notes, created_by_type, sources, created_at, updated_at)
SELECT gen_random_uuid(), 'ANATO', 'anato', 2027, 'ANATO', 'https://vitrinaturistica.anato.org', 'trade_fair', 'CO', 'Bogotá',
       (SELECT id FROM venues WHERE normalized_name = 'corferias' AND lower(city) = 'bogotá' LIMIT 1), 'in_person',
       DATE '2027-02-24', DATE '2027-02-26', ARRAY['tourism']::text[], 'in_campaign', NULL, 'Vitrina Turística ANATO 2027.', 'user', '[]'::jsonb, now(), now()
WHERE NOT EXISTS (SELECT 1 FROM events WHERE normalized_name = 'anato' AND edition = 2027 AND deleted_at IS NULL);

-- =====================================================================================
-- PASO 3 — Asociar los leads (criterio A). Se detiene si no son exactamente los esperados.
-- =====================================================================================
DO $$
DECLARE
    esperados  constant int := 24;   -- cámbialo solo si el PASO 1 justifica otro número
    evento     uuid;
    candidatos int;
    asociados  int;
BEGIN
    SELECT id INTO evento FROM events WHERE normalized_name = 'anato' AND edition = 2027 AND deleted_at IS NULL;

    CREATE TEMP TABLE anato_candidatos ON COMMIT DROP AS
    SELECT c.id
    FROM contacts c
    JOIN (SELECT DISTINCT lower(i->>'email') AS email
          FROM import_batches b, jsonb_array_elements(b.errors) i
          WHERE i->>'result' = 'warning' AND i->>'reason' ILIKE 'No existe el evento%anato%') a ON a.email = c.email
    WHERE c.deleted_at IS NULL AND c.event_id IS NULL;

    SELECT count(*) INTO candidatos FROM anato_candidatos;
    SELECT count(*) INTO asociados FROM contacts WHERE event_id = evento AND deleted_at IS NULL;

    IF candidatos = 0 AND asociados >= esperados THEN
        RAISE NOTICE 'Nada que hacer: ya hay % contactos asociados a ANATO 2027.', asociados;
        RETURN;
    END IF;
    IF candidatos <> esperados THEN
        RAISE EXCEPTION 'Se esperaban % contactos y el criterio encontró %. No se asoció nada (se deshace todo el script).', esperados, candidatos;
    END IF;

    UPDATE contacts SET event_id = evento, updated_at = now() WHERE id IN (SELECT id FROM anato_candidatos);
    RAISE NOTICE 'Asociados % contactos a ANATO 2027.', candidatos;
END $$;

COMMIT;

-- Verificación: debe dar 24.
-- SELECT count(*) FROM contacts c JOIN events e ON e.id = c.event_id WHERE c.deleted_at IS NULL AND e.normalized_name = 'anato' AND e.edition = 2027;
--
-- Reversa (solo de este script):
-- BEGIN;
-- UPDATE contacts SET event_id = NULL, updated_at = now() WHERE event_id = (SELECT id FROM events WHERE normalized_name = 'anato' AND edition = 2027 AND deleted_at IS NULL);
-- DELETE FROM events WHERE normalized_name = 'anato' AND edition = 2027;   -- solo si no tiene oportunidades ni lotes
-- COMMIT;
