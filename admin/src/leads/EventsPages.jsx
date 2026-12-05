import { useEffect, useState } from 'react';
import { ArrowLeft, Edit3, Plus, Search, Trash2 } from 'lucide-react';
import { Link, Route, useNavigate, useParams } from 'react-router-dom';
import { Layout, apiMessage } from '../ui/Layout';
import { useAdminAuth } from '../auth/AdminAuthContext';
import { AdminApiError } from '../api/apiClient';
import { leadsRepository } from './leadsRepository';
import { eventImpactLabels, eventStatusLabels, industryLabels, label, lifecycleStatusLabels, lifecycleStatusOrder } from './leadLabels';
import { Field, LeadsGuard, Modal, Pagination, Select, StatusBadge } from './LeadsPages';
import { dateOnly, dateTime } from './leadDates';
import { invalidateLeadOptions } from './useLeadOptions';

const conflict = (error, what) => error instanceof AdminApiError && error.code === 'concurrency_conflict' ? `${what} cambió desde otra sesión. Recarga para ver la versión actual.` : apiMessage(error);
const fieldError = (errors, key) => errors[key]?.[0] && <small className="error">{errors[key][0]}</small>;
const numberOrNull = (value) => value === '' || value == null ? null : Number(value);
const textOrNull = (value) => typeof value === 'string' && value.trim() === '' ? null : value;
const dateRange = (start, end) => !start ? '—' : !end || end === start ? dateOnly(`${start}T12:00:00`) : `${dateOnly(`${start}T12:00:00`)} – ${dateOnly(`${end}T12:00:00`)}`;
const useCanWrite = () => useAdminAuth().hasPermission('leads.write');

// ---------- Sedes ----------

const blankVenue = { name: '', city: '', country: '', address: '', capacity: '', website: '', notes: '' };

function VenueDialog({ venue, onClose, onSaved }) {
  const [form, setForm] = useState(venue ? { ...blankVenue, ...Object.fromEntries(Object.entries(venue).map(([key, value]) => [key, value ?? ''])) } : blankVenue);
  const [errors, setErrors] = useState({}); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  const set = (key) => (event) => setForm((current) => ({ ...current, [key]: event.target.value }));
  const save = async (event) => {
    event.preventDefault(); if (saving) return; setSaving(true); setError(''); setErrors({});
    const input = { name: form.name, city: textOrNull(form.city), country: textOrNull(form.country), address: textOrNull(form.address), capacity: numberOrNull(form.capacity), website: textOrNull(form.website), notes: textOrNull(form.notes) };
    try { onSaved(venue ? await leadsRepository.updateVenue(venue.id, input, venue.rowVersion) : await leadsRepository.createVenue(input)); }
    catch (value) { if (value instanceof AdminApiError) setErrors(value.fieldErrors ?? {}); setError(conflict(value, 'La sede')); } finally { setSaving(false); }
  };
  return <Modal title={venue ? `Editar sede · ${venue.name}` : 'Nueva sede'} onClose={onClose}><form className="fields" onSubmit={save}>
    <label className="full">Nombre<input required autoFocus value={form.name} maxLength={250} onChange={set('name')}/>{fieldError(errors, 'name')}</label>
    <label>Ciudad<input value={form.city} maxLength={120} onChange={set('city')}/></label>
    <label>País<input value={form.country} maxLength={80} placeholder="CO" onChange={set('country')}/></label>
    <label className="full">Dirección<input value={form.address} maxLength={300} onChange={set('address')}/></label>
    <label>Capacidad aproximada<input type="number" min="1" value={form.capacity} onChange={set('capacity')}/>{fieldError(errors, 'capacity')}</label>
    <label>Sitio web<input value={form.website} maxLength={500} placeholder="corferias.com" onChange={set('website')}/>{fieldError(errors, 'website')}</label>
    <label className="full">Notas<textarea rows={3} value={form.notes} onChange={set('notes')}/></label>
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full"><button type="button" onClick={onClose}>Cancelar</button><button className="dark" disabled={saving}>{saving ? 'Guardando…' : 'Guardar sede'}</button></div>
  </form></Modal>;
}

function VenuesPage() {
  const canWrite = useCanWrite();
  const [search, setSearch] = useState(''); const [page, setPage] = useState(1); const [result, setResult] = useState(null); const [loading, setLoading] = useState(true); const [error, setError] = useState(''); const [notice, setNotice] = useState('');
  const [editing, setEditing] = useState(null); const [refresh, setRefresh] = useState(0);
  useEffect(() => {
    let active = true;
    const timer = setTimeout(() => { setLoading(true); leadsRepository.getVenues({ search: search || undefined, page, pageSize: 25 }).then((value) => { if (active) { setResult(value); setError(''); } }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); }); }, 250);
    return () => { active = false; clearTimeout(timer); };
  }, [search, page, refresh]);
  const saved = (venue, message) => { setEditing(null); setNotice(message ?? `Sede "${venue.name}" guardada.`); setRefresh((value) => value + 1); };
  const remove = async (venue) => {
    if (!confirm(`¿Borrar la sede "${venue.name}"? Esta acción no se puede deshacer.`)) return;
    setError(''); setNotice('');
    try { await leadsRepository.deleteVenue(venue.id, venue.rowVersion); saved(venue, `Sede "${venue.name}" borrada.`); } catch (value) { setError(conflict(value, 'La sede')); }
  };
  return <Layout title="Sedes" action={canWrite && <div className="headerActions"><button className="dark" onClick={() => setEditing('new')}><Plus/>Nueva sede</button></div>}><div className="content">
    {error && <p className="error">{error}</p>}{notice && <p className="notice">{notice}</p>}
    <div className="tabletools"><label><Search/><input placeholder="Nombre o ciudad" value={search} onChange={(event) => { setSearch(event.target.value); setPage(1); }}/></label></div>
    <div className="table venuesTable"><div className="tr th"><span>Sede</span><span>Ciudad</span><span>Dirección</span><span>Capacidad</span><span>Eventos</span><span>Acciones</span></div>
      {loading && !result ? <p className="tableState">Cargando sedes…</p> : !result?.items.length ? <p className="tableState">No hay sedes{search ? ' para esta búsqueda' : ''}.</p> : result.items.map((item) => <div className="tr" key={item.id}>
        <span><b>{item.name}</b>{item.website && <small className="muted"><a href={item.website} target="_blank" rel="noreferrer noopener">{item.website.replace(/^https?:\/\//, '')}</a></small>}</span>
        <span>{[item.city, item.country].filter(Boolean).join(', ') || '—'}</span>
        <span>{item.address || '—'}</span>
        <span>{item.capacity != null ? new Intl.NumberFormat('es-CO').format(item.capacity) : '—'}</span>
        <span>{item.eventCount}</span>
        <span className="actions">{canWrite && <><button title="Editar" onClick={() => setEditing(item)}><Edit3/></button><button title={item.eventCount ? 'Tiene eventos: no se puede borrar' : 'Borrar'} disabled={item.eventCount > 0} onClick={() => remove(item)}><Trash2/></button></>}</span>
      </div>)}
    </div>
    {result && <Pagination page={page} pages={Math.max(result.totalPages, 1)} loading={loading} onChange={setPage}/>}
    {editing && <VenueDialog venue={editing === 'new' ? null : editing} onClose={() => setEditing(null)} onSaved={(venue) => saved(venue)}/>}
  </div></Layout>;
}

// ---------- Eventos ----------

const blankEvent = { name: '', edition: '', venueId: '', city: '', country: '', startDate: '', endDate: '', sector: '', estimatedAttendees: '', impact: '', website: '', status: 'prospect', notes: '' };

function EventDialog({ leadEvent, onClose, onSaved }) {
  const [form, setForm] = useState(leadEvent ? { ...blankEvent, ...Object.fromEntries(Object.entries(leadEvent).map(([key, value]) => [key, value ?? ''])), sector: leadEvent.sectors?.[0] ?? '' } : blankEvent);
  const [venues, setVenues] = useState([]); const [errors, setErrors] = useState({}); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  useEffect(() => { let active = true; leadsRepository.getVenues({ pageSize: 100 }).then((value) => { if (active) setVenues(value.items); }).catch(() => {}); return () => { active = false; }; }, []);
  const set = (key) => (value) => setForm((current) => ({ ...current, [key]: value?.target ? value.target.value : value }));
  const badDates = form.startDate && form.endDate && form.endDate < form.startDate;
  const save = async (event) => {
    event.preventDefault(); if (saving || badDates) return; setSaving(true); setError(''); setErrors({});
    const input = { name: form.name, edition: numberOrNull(form.edition), venueId: form.venueId || null, city: textOrNull(form.city), country: textOrNull(form.country), startDate: form.startDate || null, endDate: form.endDate || null,
      sectors: form.sector ? [form.sector] : [], estimatedAttendees: numberOrNull(form.estimatedAttendees), impact: form.impact || null, website: textOrNull(form.website), status: form.status, notes: textOrNull(form.notes) };
    try { const value = leadEvent ? await leadsRepository.updateEvent(leadEvent.id, input, leadEvent.rowVersion) : await leadsRepository.createEvent(input); invalidateLeadOptions(); onSaved(value); }
    catch (value) { if (value instanceof AdminApiError) setErrors(value.fieldErrors ?? {}); setError(conflict(value, 'El evento')); } finally { setSaving(false); }
  };
  return <Modal title={leadEvent ? `Editar · ${leadEvent.displayName}` : 'Nuevo evento'} onClose={onClose}><form className="fields" onSubmit={save}>
    <label>Nombre<input required autoFocus value={form.name} maxLength={250} placeholder="ANATO" onChange={set('name')}/>{fieldError(errors, 'name')}</label>
    <label>Edición (año)<input type="number" min="1900" max="2200" value={form.edition} placeholder="2027" onChange={set('edition')}/>{fieldError(errors, 'edition')}</label>
    <label>Sede<select value={form.venueId} onChange={set('venueId')}><option value="">Sin sede</option>{venues.map((item) => <option key={item.id} value={item.id}>{item.name}{item.city ? ` · ${item.city}` : ''}</option>)}</select><small className="muted"><Link to="/sedes" target="_blank">Gestionar sedes</Link></small></label>
    <label>Ciudad<input value={form.city} maxLength={120} placeholder="Si se deja vacía, la de la sede" onChange={set('city')}/></label>
    <label>Fecha de inicio<input type="date" value={form.startDate} onChange={set('startDate')}/></label>
    <label>Fecha de fin<input type="date" min={form.startDate || undefined} value={form.endDate} onChange={set('endDate')}/>{badDates ? <small className="error">Debe ser igual o posterior al inicio.</small> : fieldError(errors, 'endDate')}</label>
    <label>Sector<Select value={form.sector} onChange={set('sector')} labels={industryLabels} empty="Sin definir"/></label>
    <label>Público estimado<input type="number" min="0" value={form.estimatedAttendees} onChange={set('estimatedAttendees')}/></label>
    <label>Impacto<Select value={form.impact} onChange={set('impact')} labels={eventImpactLabels} empty="Sin definir"/></label>
    <label>Estado<Select value={form.status} onChange={set('status')} labels={eventStatusLabels}/></label>
    <label className="full">Sitio web<input value={form.website} maxLength={500} onChange={set('website')}/>{fieldError(errors, 'website')}</label>
    <label className="full">Notas<textarea rows={3} value={form.notes} onChange={set('notes')}/></label>
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full"><button type="button" onClick={onClose}>Cancelar</button><button className="dark" disabled={saving || badDates}>{saving ? 'Guardando…' : 'Guardar evento'}</button></div>
  </form></Modal>;
}

const EventStatusBadge = ({ status }) => <em className={`leadBadge event-${status}`}>{label(eventStatusLabels, status)}</em>;

function EventsPage() {
  const navigate = useNavigate(); const canWrite = useCanWrite();
  const [filters, setFilters] = useState({ search: '', status: '', city: '', from: '', to: '' }); const [page, setPage] = useState(1);
  const [result, setResult] = useState(null); const [loading, setLoading] = useState(true); const [error, setError] = useState(''); const [creating, setCreating] = useState(false);
  const set = (key) => (value) => { setFilters((current) => ({ ...current, [key]: value?.target ? value.target.value : value })); setPage(1); };
  const badRange = filters.from && filters.to && filters.to < filters.from;
  useEffect(() => {
    if (badRange) return undefined;
    let active = true;
    const timer = setTimeout(() => { setLoading(true); leadsRepository.getEvents({ ...filters, page, pageSize: 25 }).then((value) => { if (active) { setResult(value); setError(''); } }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); }); }, 250);
    return () => { active = false; clearTimeout(timer); };
  }, [filters, page, badRange]);
  return <Layout title="Eventos" action={<div className="headerActions"><Link className="viewToggle" to="/sedes">Sedes</Link>{canWrite && <button className="dark" onClick={() => setCreating(true)}><Plus/>Nuevo evento</button>}</div>}><div className="content">
    {error && <p className="error">{error}</p>}
    <div className="tabletools leadFilters">
      <label><Search/><input placeholder="Nombre del evento" value={filters.search} onChange={set('search')}/></label>
      <Select value={filters.status} onChange={set('status')} labels={eventStatusLabels} empty="Todos los estados"/>
      <label><input placeholder="Ciudad" value={filters.city} onChange={set('city')}/></label>
      <label className="dateFilter">Desde<input type="date" value={filters.from} onChange={set('from')}/></label>
      <label className="dateFilter">Hasta<input type="date" value={filters.to} min={filters.from || undefined} onChange={set('to')}/></label>
    </div>
    {badRange && <p className="error">La fecha final del filtro debe ser igual o posterior a la inicial.</p>}
    <div className="table eventsTable"><div className="tr th"><span>Evento</span><span>Fechas</span><span>Sede / ciudad</span><span>Sector</span><span>Impacto</span><span>Estado</span><span>Leads</span></div>
      {loading && !result ? <p className="tableState">Cargando eventos…</p> : !result?.items.length ? <p className="tableState">No hay eventos para estos filtros.</p> : result.items.map((item) => <button className="tr requestRow" key={item.id} onClick={() => navigate(`/eventos/${item.id}`)}>
        <span><b>{item.displayName}</b></span>
        <span>{dateRange(item.startDate, item.endDate)}</span>
        <span>{[item.venueName, item.city].filter(Boolean).join(' · ') || '—'}</span>
        <span>{item.sectors.map((sector) => label(industryLabels, sector)).join(', ') || '—'}</span>
        <span>{label(eventImpactLabels, item.impact)}</span>
        <span><EventStatusBadge status={item.status}/></span>
        <span>{item.contactCount}</span>
      </button>)}
    </div>
    {result && <Pagination page={page} pages={Math.max(result.totalPages, 1)} loading={loading} onChange={setPage}/>}
    {creating && <EventDialog onClose={() => setCreating(false)} onSaved={(value) => navigate(`/eventos/${value.id}`)}/>}
  </div></Layout>;
}

function EventDetailPage() {
  const { id } = useParams(); const navigate = useNavigate(); const canWrite = useCanWrite();
  const [leadEvent, setLeadEvent] = useState(null); const [error, setError] = useState(''); const [notice, setNotice] = useState(''); const [editing, setEditing] = useState(false);
  const [status, setStatus] = useState(''); const [page, setPage] = useState(1); const [leads, setLeads] = useState(null); const [loadingLeads, setLoadingLeads] = useState(true);
  useEffect(() => { let active = true; leadsRepository.getEvent(id).then((value) => { if (active) setLeadEvent(value); }).catch((value) => { if (active) setError(apiMessage(value)); }); return () => { active = false; }; }, [id]);
  useEffect(() => {
    let active = true;
    Promise.resolve().then(() => { if (active) setLoadingLeads(true); return leadsRepository.getContacts({ eventId: id, status: status || undefined, sort: 'name', page, pageSize: 25 }); })
      .then((value) => { if (active) setLeads(value); }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoadingLeads(false); });
    return () => { active = false; };
  }, [id, status, page]);
  const remove = async () => {
    if (!confirm(`¿Borrar el evento "${leadEvent.displayName}"?`)) return;
    try { await leadsRepository.deleteEvent(leadEvent.id, leadEvent.rowVersion); invalidateLeadOptions(); navigate('/eventos'); } catch (value) { setError(conflict(value, 'El evento')); }
  };
  if (!leadEvent) return <Layout title="Evento"><div className="content">{error ? <><p className="error">{error}</p><Link to="/eventos">Volver a eventos</Link></> : 'Cargando evento…'}</div></Layout>;
  const { summary } = leadEvent;
  const rate = (value) => summary.contacts ? ` · ${Math.round(value / summary.contacts * 100)}%` : '';
  return <Layout title={leadEvent.displayName} action={<div className="headerActions"><Link className="viewToggle" to="/eventos"><ArrowLeft/>Eventos</Link>{canWrite && <button className="dark" onClick={() => setEditing(true)}><Edit3/>Editar</button>}</div>}><div className="content leadDetail">
    {error && <p className="error">{error}</p>}{notice && <p className="notice">{notice}</p>}
    <section className="formcard leadSummary"><div className="badgeGroup"><EventStatusBadge status={leadEvent.status}/>{leadEvent.impact && <em className={`leadBadge impact-${leadEvent.impact}`}>Impacto {label(eventImpactLabels, leadEvent.impact).toLowerCase()}</em>}</div>
      <div className="leadNumbers"><span><b>{summary.contacts}</b><small>leads</small></span><span><b>{summary.contacted}</b><small>contactados{rate(summary.contacted)}</small></span><span><b>{summary.replied}</b><small>respondieron{rate(summary.replied)}</small></span><span><b>{summary.opportunities}</b><small>oportunidades</small></span></div>
    </section>
    <div className="requestColumns"><section className="formcard requestDetail"><h2>Datos</h2><dl>
      <Field title="Fechas">{dateRange(leadEvent.startDate, leadEvent.endDate)}</Field>
      <Field title="Sede">{leadEvent.venueName}</Field>
      <Field title="Ciudad">{[leadEvent.city, leadEvent.country].filter(Boolean).join(', ') || null}</Field>
      <Field title="Sector">{leadEvent.sectors.map((sector) => label(industryLabels, sector)).join(', ') || null}</Field>
      <Field title="Público estimado">{leadEvent.estimatedAttendees != null ? new Intl.NumberFormat('es-CO').format(leadEvent.estimatedAttendees) : null}</Field>
      <Field title="Sitio web">{leadEvent.website && <a href={leadEvent.website} target="_blank" rel="noreferrer noopener">{leadEvent.website.replace(/^https?:\/\//, '')}</a>}</Field>
      <Field title="Actualizado">{dateTime(leadEvent.updatedAt)}</Field>
    </dl>{leadEvent.notes && <p className="leadNotes">{leadEvent.notes}</p>}</section>
    <section className="formcard"><h2>Siguiente paso con estos leads</h2><p className="muted">Para registrar un correo enviado a varios leads del evento, ábrelos en la lista, selecciónalos y usa "Marcar como contactados".</p><Link className="viewToggle" to={`/leads?eventId=${leadEvent.id}`}>Ver en la lista de leads</Link></section></div>
    <section className="formcard"><div className="panelhead"><h2>Leads del evento</h2><Select value={status} onChange={(value) => { setStatus(value); setPage(1); }} labels={lifecycleStatusLabels} values={lifecycleStatusOrder} empty="Todos los estados"/></div>
      <div className="table eventLeadsTable"><div className="tr th"><span>Contacto</span><span>Empresa</span><span>Estado</span><span>Último contacto</span><span>Responsable</span></div>
        {loadingLeads && !leads ? <p className="tableState">Cargando leads…</p> : !leads?.items.length ? <p className="tableState">No hay leads{status ? ' en este estado' : ' asociados a este evento'}.</p> : leads.items.map((item) => <button className="tr requestRow" key={item.id} onClick={() => navigate(`/leads/${item.id}`)}>
          <span><b>{item.displayName}</b><small className="muted">{item.jobTitle || item.email}</small></span><span>{item.companyName || '—'}</span><span><StatusBadge status={item.lifecycleStatus}/></span><span>{dateOnly(item.lastContactAt)}</span><span>{item.ownerName || 'Sin asignar'}</span>
        </button>)}
      </div>
      {leads && leads.totalPages > 1 && <Pagination page={page} pages={leads.totalPages} loading={loadingLeads} onChange={setPage}/>}
    </section>
    {canWrite && <p><button className="dangerLink" disabled={summary.contacts > 0} title={summary.contacts ? 'Tiene leads asociados: no se puede borrar. Puedes marcarlo como descartado.' : ''} onClick={remove}><Trash2/>Borrar evento</button></p>}
    {editing && <EventDialog leadEvent={leadEvent} onClose={() => setEditing(false)} onSaved={(value) => { setLeadEvent(value); setEditing(false); setNotice('Evento actualizado.'); }}/>}
  </div></Layout>;
}

/** Rutas de eventos y sedes (se montan dentro de la ruta protegida de App). */
export function EventsRoutes() {
  return <>
    <Route path="/eventos" element={<LeadsGuard><EventsPage/></LeadsGuard>}/>
    <Route path="/eventos/:id" element={<LeadsGuard><EventDetailPage/></LeadsGuard>}/>
    <Route path="/sedes" element={<LeadsGuard><VenuesPage/></LeadsGuard>}/>
  </>;
}
