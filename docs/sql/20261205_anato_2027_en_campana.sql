-- Marca el evento existente "Vitrina Turística ANATO" 2027 como en campaña y de impacto alto.
-- REQUIERE la migración de la fase 5 aplicada antes (20261205_leads_fase5_eventos_sedes_correos.sql):
-- sin ella no existe la columna impact y el script falla sin cambiar nada.
-- No crea eventos ni sedes y no toca contactos (los 24 ya están asociados a este evento).
-- Idempotente. Si la sede del evento no es Corferias, se detiene sin cambiar nada y lo informa.

BEGIN;

DO $$
DECLARE
    evento constant uuid := 'a61644a1-a353-45ef-a569-a84aa7626deb';
    sede   text;
    filas  int;
BEGIN
    IF NOT EXISTS (SELECT 1 FROM events WHERE id = evento AND deleted_at IS NULL) THEN
        RAISE EXCEPTION 'No existe el evento % (o está borrado). No se cambió nada.', evento;
    END IF;

    SELECT v.name INTO sede FROM events e LEFT JOIN venues v ON v.id = e.venue_id WHERE e.id = evento;
    IF sede IS NULL OR lower(sede) <> 'corferias' THEN
        RAISE EXCEPTION 'La sede del evento es "%", no Corferias. No se cambió nada: revísalo antes de seguir.', coalesce(sede, 'sin sede');
    END IF;

    UPDATE events SET status = 'in_campaign', impact = 'high', updated_at = now()
    WHERE id = evento AND deleted_at IS NULL AND (status <> 'in_campaign' OR impact IS DISTINCT FROM 'high');
    GET DIAGNOSTICS filas = ROW_COUNT;
    RAISE NOTICE '%', CASE WHEN filas = 1 THEN 'Evento actualizado: en campaña, impacto alto (sede Corferias).' ELSE 'Nada que hacer: el evento ya estaba en campaña con impacto alto.' END;
END $$;

COMMIT;

-- Verificación:
-- SELECT e.name, e.edition, e.status, e.impact, v.name AS sede, (SELECT count(*) FROM contacts c WHERE c.event_id = e.id AND c.deleted_at IS NULL) AS contactos
-- FROM events e LEFT JOIN venues v ON v.id = e.venue_id WHERE e.id = 'a61644a1-a353-45ef-a569-a84aa7626deb';
--
-- Reversa (deja el evento como lo dejó la migración):
-- UPDATE events SET status = 'prospect', impact = NULL, updated_at = now() WHERE id = 'a61644a1-a353-45ef-a569-a84aa7626deb';
