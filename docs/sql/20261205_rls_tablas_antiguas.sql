-- Activa RLS en las 23 tablas anteriores al módulo de leads (22 de la app + __EFMigrationsHistory).
-- Contexto: ni el sitio, ni el admin, ni las funciones de Netlify usan la anon key ni consultan
-- Supabase directo. Todo pasa por el API .NET, que se conecta por Postgres con el rol dueño
-- de las tablas, y ese rol no está sujeto a RLS. Storage usa la secret key y no depende de estas tablas.
-- Sin políticas, anon y authenticated quedan sin acceso, igual que en las tablas de leads.
-- No modifica datos. Es idempotente y corre en una sola transacción.

-- PASO 0 (correr ANTES, por separado). El rol del API debe aparecer como dueño, o tener rolbypassrls = true.
--   SELECT current_user;  -- conectado con la MISMA cadena que usa el API
--   SELECT tablename, tableowner FROM pg_tables WHERE schemaname = 'public' AND tablename = 'project_requests';
--   SELECT rolname, rolbypassrls FROM pg_roles WHERE rolname = current_user;
-- Si el dueño no es el rol del API y rolbypassrls = false, NO apliques este script.

BEGIN;

DO $$
DECLARE t text;
BEGIN
  FOREACH t IN ARRAY ARRAY[
    '__EFMigrationsHistory',
    'admin_sessions','admin_user_roles','admin_users','audit_log','email_deliveries','otp_challenges','roles',
    'modalities','service_categories','solutions','solution_features','solution_media','solution_modalities',
    'solution_relations','solution_seo','solution_tags','solution_use_cases','tags','use_cases',
    'project_requests','project_request_items','project_request_status_history'
  ] LOOP
    IF to_regclass(format('public.%I', t)) IS NULL THEN
      RAISE EXCEPTION 'No existe la tabla public.%; revisa antes de seguir', t;
    END IF;
    EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY', t);
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon') THEN EXECUTE format('REVOKE ALL ON TABLE public.%I FROM anon', t); END IF;
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN EXECUTE format('REVOKE ALL ON TABLE public.%I FROM authenticated', t); END IF;
  END LOOP;
END $$;

COMMIT;

-- Verificación: debe devolver 0 filas.
--   SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND NOT rowsecurity;

-- Reversa (si el API dejara de leer o escribir): para cada tabla,
--   ALTER TABLE public.<tabla> DISABLE ROW LEVEL SECURITY;
-- Los GRANT revocados a anon y authenticated no se restauran; el API no los usa.
