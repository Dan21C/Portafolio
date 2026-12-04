# Despliegue del módulo de leads (fases 1 a 4)

Esta guía lleva a producción:
- El modelo de leads.
- La API de contactos, empresas e interacciones.
- El importador (Hunter y Hoja APX).
- La interfaz del CRM.

Las fases 5 a 7 (eventos y segmentos, integraciones con API key, jobs y dashboard) quedan pausadas.

Todo lo que dice "ensayado" se probó en una base local creada con las migraciones de `main`.

## Resumen del orden

1. Verificar a qué base apunta producción y en qué migración está.
2. **Respaldo obligatorio:** confirmar el respaldo de Supabase y hacer un `pg_dump` completo verificado. Sin esto no se sigue.
3. Aplicar el script SQL revisado.
4. Desplegar el API nuevo.
5. Mergear la PR y publicar el frontend.
6. Crear el usuario Comercial.
7. Correr el backfill en seco y revisarlo; después, la corrida real.
8. Hacer la prueba de humo en producción.

El esquema nuevo es compatible con el API actual. Por eso el script se aplica **antes** de desplegar el código. Si algo falla después, se puede volver al API anterior sin tocar la base.

---

## 1. Verificaciones previas

### ¿A qué base apunta producción?

1. **Variable del API:** en el gestor de secretos del proveedor del API, revisa `ConnectionStrings__ApxDatabase`. Anota el host, el puerto y el usuario, sin copiar la contraseña a ningún lado. En Supabase, el host incluye la referencia del proyecto (`db.<ref>.supabase.co`, o `<ref>` dentro del usuario del pooler).
2. **Proyecto de Supabase:** compara esa referencia con la del proyecto en Supabase (Project Settings → General → Reference ID).
3. **Estado de la base:** en el SQL Editor de **ese** proyecto, corre:

   ```sql
   select current_database(), now();
   select "MigrationId" from "__EFMigrationsHistory" order by 1 desc limit 3;
   select to_regclass('public.contacts') as tabla_contacts;   -- debe ser NULL
   select count(*) as solicitudes, count(*) filter (where status = 'New') as nuevas from project_requests;
   ```

   - La última migración debe ser `20260818171216_DashboardReportingIndexes`.
   - `tabla_contacts` debe venir vacío.
   - Si alguno de los dos no coincide, **detente**: la base no está en el estado esperado.

### `Database:InitializeOnStartup`

- **Valor esperado:** `false`, o la variable sin definir.
- **Dónde revisarlo:** en las variables del API (`Database__InitializeOnStartup`).
- **Por qué importa:**
  - Con `ASPNETCORE_ENVIRONMENT=Production`, el API se niega a arrancar si este valor es `true` (validación en `ProductionConfiguration.cs`).
  - Así la migración nunca corre sola al arrancar; se aplica a mano con el script del paso 3.
- **Revisa también:**
  - Que `ASPNETCORE_ENVIRONMENT` sea `Production`.
  - Que `Auth__EnableDevelopmentOtpDisclosure` no esté en `true`.

### Respaldo (OBLIGATORIO antes del script SQL)

**No apliques el script SQL sin tener los dos respaldos de abajo y sin haber verificado el archivo.** Si algo falla en este paso, detente.

**1. Respaldo de Supabase.** En Database → Backups, confirma que existe un respaldo diario de hoy o que PITR está activo. Anota la hora exacta, en UTC, antes de empezar. Ese es el punto de restauración del plan de reversa.

**2. Respaldo manual completo con `pg_dump`.**

- **Versión:** usa `pg_dump` de la misma versión mayor que el Postgres de Supabase, o una más nueva (`pg_dump --version`; la del servidor sale con `select version();`). Si no la tienes instalada, usa la imagen de Docker de abajo.
- **Conexión:** usa la conexión directa o el pooler en modo sesión (puerto 5432), nunca el 6543.

Comando exacto en PowerShell, desde la carpeta del repo:

```powershell
# Carpeta FUERA del repo; no subas respaldos a git.
$dir = "$HOME\Documents\apx-respaldos"
New-Item -ItemType Directory -Force $dir | Out-Null
$stamp = (Get-Date).ToUniversalTime().ToString("yyyyMMdd-HHmm")
$env:PROD_DB_URL = Read-Host "Cadena de conexión de producción (puerto 5432)"

# Formato custom (-Fc): comprimido y restaurable por tabla con pg_restore.
pg_dump "$env:PROD_DB_URL" -Fc --no-owner --no-privileges --schema=public `
  -f "$dir\apx-prod-antes-leads-$stamp.dump"
```

Si no tienes `pg_dump` local, el comando equivalente con Docker es:

```powershell
docker run --rm -v "${dir}:/backup" postgres:17 `
  pg_dump "$env:PROD_DB_URL" -Fc --no-owner --no-privileges --schema=public `
  -f "/backup/apx-prod-antes-leads-$stamp.dump"
```

Ajusta `postgres:17` a la versión mayor de tu servidor.

**3. Verifica el respaldo antes de seguir:**

```powershell
Get-Item "$dir\apx-prod-antes-leads-$stamp.dump" | Select-Object Name, Length   # no debe pesar 0
pg_restore --list "$dir\apx-prod-antes-leads-$stamp.dump" | Select-String "TABLE DATA" # debe listar project_requests
```

**Dónde guardarlo:**

- **Local:** en `Documents\apx-respaldos`, fuera del repo.
- **Segunda copia:** en un almacenamiento privado, por ejemplo una carpeta personal de Drive o OneDrive sin compartir.
- **Contenido sensible:** el archivo trae datos personales de clientes. No lo envíes por chat ni correo y no lo subas a git.
- **Cuánto tiempo:** consérvalo al menos 30 días.
- **Al terminar:** cierra la terminal o ejecuta `Remove-Item Env:PROD_DB_URL`.

**Restaurar** solo si lo exige el nivel 5 del plan de reversa, y siempre primero en una base de prueba:

```powershell
pg_restore --no-owner --no-privileges -d "$env:DESTINO_DB_URL" "$dir\apx-prod-antes-leads-<stamp>.dump"
```

---

## 2. Ramas: una sola PR

Las ramas están apiladas: `fase1 → fase2 → fase3 → fase4`. `feat/leads-fase4-frontend` contiene todo. La recomendación es **una sola PR de `feat/leads-fase4-frontend` a `main`**:

- **Tipo de merge:** **"Create a merge commit"**, no squash. Así se conservan los commits de cada fase y la reversa del código es un solo `git revert -m 1 <commit-del-merge>`.
- **Ramas intermedias:** `feat/leads-fase1-modelo`, `-fase2-api` y `-fase3-hunter` no se mergean por separado. Se pueden borrar cuando la PR esté en `main`.
- **Revisión:** revisa la PR completa en GitHub, sobre todo `docs/sql/20261204_leads_fases_1_a_4.sql`.

Netlify publica el frontend al mergear a `main`. Para que el admin nuevo no salga antes que el API nuevo:
- **Opción A:** pausa la publicación automática (Netlify → Deploys → Stop auto publishing) y publica el deploy cuando el API esté arriba.
- **Opción B:** despliega el API antes de mergear.

---

## 3. Migración: script SQL revisado (recomendado)

No uses la migración automática al arrancar ni `dotnet ef database update` contra producción. Aplica el script idempotente:

`docs/sql/20261204_leads_fases_1_a_4.sql` incluye las migraciones `LeadsProspectingModule` y `ContactMarketingConsent`.

### Qué hace (revisado línea por línea)

- **Transacción única:** todo va dentro de `START TRANSACTION … COMMIT`, y cada bloque solo corre si su migración no está en `__EFMigrationsHistory`.
- **Tabla existente que se toca:** solo `project_requests`. Recibe una columna nueva que admite nulos (`contact_id`), un índice y una llave foránea `ON DELETE SET NULL`. No modifica ni borra filas.
- **Crea:** las tablas `companies`, `contacts`, `interactions`, `opportunities`, `lead_sources`, `events`, `venues`, `segments`, `sequences`, `sequence_steps`, `contact_status_history`, `import_batches`, `api_clients` y `outbound_webhooks`.
- **Inserta, con `ON CONFLICT DO NOTHING`:**
  - el rol `Comercial`,
  - las fuentes "Manual", "Hunter – carga CSV", "Referido" y "Formulario web".
- **No incluye:** `DROP`, `DELETE`, `TRUNCATE` ni cambios de tipo de columnas existentes.

### Cómo aplicarlo

Usa la conexión **directa** o el pooler en modo sesión (puerto 5432), no el pooler en modo transacción (6543), porque es DDL:

```bash
psql "$PROD_DB_URL" -v ON_ERROR_STOP=1 -f docs/sql/20261204_leads_fases_1_a_4.sql
```

También se puede pegar en el SQL Editor de Supabase y ejecutarlo completo.

### Verificación

```sql
select "MigrationId" from "__EFMigrationsHistory" order by 1 desc limit 3;
-- 20261204172540_ContactMarketingConsent, 20261204140100_LeadsProspectingModule, 20260818171216_DashboardReportingIndexes
select name from roles order by name;                                    -- incluye Comercial
select name from lead_sources order by name;                             -- 4 fuentes
select count(*) from project_requests where contact_id is not null;      -- 0 (todavía)
```

### Ensayado

- **Idempotente:** una segunda corrida no hace nada.
- **Reversa probada:** la reversa elimina todo lo del módulo y luego el script se vuelve a aplicar sin errores.
- **Compatible con el API actual:** el API de `main` arrancó contra el esquema nuevo, `/health/ready` respondió 200 y una solicitud del formulario web se guardó bien.

---

## 4. Desplegar el API

- **Imagen:** construye la imagen desde el commit de la PR (o desde el merge) con el `backend/Dockerfile` de siempre.
- **Variables:** no hay nuevas obligatorias. La sección `Leads` de `appsettings.json` trae valores por defecto (cadencia 5 intentos / 14 días, pesos del puntaje y límites del importador).
- **Después de desplegar:** `/health/live` y `/health/ready` deben responder 200.
- **Formulario web:** desde este momento, cada solicitud nueva crea o asocia su contacto con:
  - origen "Formulario web",
  - consentimiento `opted_in`,
  - `marketing_consent = false`.

## 5. Publicar el frontend

- **Publicación:** mergea la PR o publica el deploy pausado en Netlify. El build sigue exigiendo `VITE_USE_API=true` y `VITE_API_URL`.

---

## 6. Crear tu usuario Comercial en producción

1. Entra al admin con tu usuario **Admin**.
2. Ve a **Usuarios → Nuevo usuario**.
3. Escribe tu nombre y correo, y en **Rol** elige **Comercial**. Este rol se habilitó en esta rama: antes solo existían Admin, Editor y Viewer.
4. Guarda. Llega una invitación al correo, y el acceso es con el código OTP de siempre.
5. Si el mismo correo ya es Admin, decide:
   - **Opción A:** usar otro correo para el usuario Comercial.
   - **Opción B:** quedarte como Admin, que también tiene `leads.read` y `leads.write`.

   Ten en cuenta que el reparto automático por turnos asigna los leads entre los usuarios **Comercial activos**, y solo cae al primer Admin si no hay ninguno.

Crea el usuario Comercial **antes** del backfill; si no, los contactos quedan asignados al primer Admin.

`bootstrap-admin` solo crea administradores; no sirve para este paso.

---

## 7. Backfill de solicitudes existentes

El comando necesita **la misma configuración de producción que el API**: base, correo, Supabase, CORS y demás. En modo Production valida todo eso al arrancar y falla si falta algo (ensayado). Córrelo como tarea puntual con la misma imagen y las mismas variables, no desde tu máquina.

```bash
# Ejemplo con Docker y el mismo archivo de variables del API:
docker run --rm --env-file prod.env <imagen-del-api> leads-backfill-requests --dry-run

# O en la consola o "one-off job" del proveedor, dentro del contenedor:
dotnet APX.Api.dll leads-backfill-requests --dry-run
```

**Qué muestra el modo seco (no escribe nada):**
- Una línea por solicitud sin contacto: número de solicitud y acción ("crearía contacto" o "asociaría a contacto existente").
- Al final, el total: `[dry-run] Solicitudes sin contacto: N. Crearía: X. Asociaría: Y. Fallidas: 0.`

**Qué revisar en esa salida:**
- Que N coincida con el `count(*)` de solicitudes del paso 1.
- Que "Asociaría" corresponda a correos repetidos entre solicitudes. Se deduplican por correo.

**Corrida real** (sin `--dry-run`). Es idempotente: si se repite, ya no encuentra pendientes.

```bash
dotnet APX.Api.dll leads-backfill-requests
```

**Verificación:**

```sql
select count(*) from project_requests where contact_id is null;          -- 0, salvo solicitudes sin correo ni teléfono válidos
select count(*), count(owner_id) from contacts where consent_source like 'web_form:%';
```

El comando sale con código 1 si alguna solicitud falló, y en la salida aparece cuál y por qué.

---

## 8. Prueba de humo en producción

Con tu usuario Comercial:

- [ ] El menú muestra Leads, Mis pendientes, Empresas e Importar leads.
- [ ] En **Leads** aparecen los contactos del backfill, con origen "Formulario web".
- [ ] Crear un contacto de prueba con una empresa nueva y ver el aviso de duplicado al repetir el correo.
- [ ] Cambiar el estado desde la lista y mover la tarjeta en el tablero (una transición válida y una inválida).
- [ ] Registrar una interacción y editar el próximo paso.
- [ ] Revisar Mis pendientes.
- [ ] Importar un CSV pequeño (2–3 filas) y descargar el CSV de errores.
- [ ] Enviar una solicitud real desde el formulario público y verificar que aparece como contacto.
- [ ] Borrar los contactos de prueba (botón "Eliminar contacto": borrado lógico).

---

## Plan de reversa

Ve de menor a mayor impacto y detente en el primer nivel que resuelva el problema.

| Nivel | Cuándo | Qué hacer |
|---|---|---|
| **1. Frontend** | La interfaz falla, el API está bien | Netlify → Deploys → deploy anterior → **Publish deploy**. Es instantáneo. |
| **2. API** | El API nuevo falla | Vuelve a desplegar la imagen o release anterior. **No toques la base**: el esquema nuevo es compatible con el API anterior (ensayado: arranca, `/health/ready` 200 y guarda solicitudes). |
| **3. Código en main** | Hay que sacar el módulo de `main` | `git revert -m 1 <commit-del-merge>` y PR. La base se queda como está. |
| **4. Datos del backfill** | El backfill asoció algo mal | Deshaz solo lo del backfill con el bloque SQL de abajo, ajustando la fecha. |
| **5. Esquema** (último recurso) | Hay que eliminar el módulo de la base | `pg_dump` de las tablas de leads y luego `docs/sql/20261204_leads_fases_1_a_4_REVERSA_DESTRUCTIVA.sql`. **Borra todos los datos de leads** y la columna `project_requests.contact_id`. Las solicitudes no se tocan. |

**Bloque SQL del nivel 4** (deshace solo lo del backfill):

```sql
begin;
update project_requests set contact_id = null
 where contact_id in (select id from contacts where consent_source like 'web_form:%' and created_at >= '<hora-del-backfill>');
update contacts set deleted_at = now()
 where consent_source like 'web_form:%' and created_at >= '<hora-del-backfill>';
commit;
```

Si el respaldo de Supabase (PITR) fuera necesario, no restaures sobre la base en uso sin un plan. Restaurar a la hora anotada en el paso 1 deshace **también** las solicitudes que hayan entrado después.

---

## Qué queda fuera de este despliegue

- **Fase 5:** eventos, segmentos y pipeline de oportunidades.
- **Fase 6:** API para agentes con API key, idempotencia y OpenAPI. Las tablas `api_clients` y `outbound_webhooks` quedan creadas pero sin uso.
- **Fase 7:** dashboard de leads y jobs (unresponsive, eventos pasados, festivos).
- **Formulario público:** la casilla "acepto recibir información comercial".
- **Importador:** el mapeo por defecto se ajustará con un CSV real de Hunter.
