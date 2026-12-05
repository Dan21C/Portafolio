import { useCallback, useEffect, useMemo, useState } from 'react';
import { AlertTriangle, ArrowLeft, CalendarClock, CornerDownLeft, Download, Edit3, LayoutGrid, List, Mail, MessageSquarePlus, Plus, Search, Send, Trash2, Upload, UserRoundCog } from 'lucide-react';
import { Link, Route, useLocation, useNavigate, useParams } from 'react-router-dom';
import { Layout, apiMessage } from '../ui/Layout';
import { useAdminAuth } from '../auth/AdminAuthContext';
import { AdminApiError } from '../api/apiClient';
import { leadsRepository, toContactInput } from './leadsRepository';
import {
  activeStatuses, actorTypeLabels, bulkResultLabels, channelLabels, consentStatusLabels, decisionRoleLabels, departmentLabels, directionLabels, emailStatusLabels, icpFitLabels,
  importConsentOptions, importFieldLabels, importProfileLabels, importResultLabels, importStatusLabels, industryLabels, label, legitimateInterestWarning,
  lifecycleStatusLabels, lifecycleStatusOrder, opportunityStageLabels, outcomeLabels, replyOutcomes, seniorityLabels, sizeRangeLabels, statusesRequiringReason,
} from './leadLabels';
import { dateOnly, dateTime, fromLocalInput, toLocalInput } from './leadDates';
import { useLeadOptions } from './useLeadOptions';

// Utilidades compartidas

const conflictMessage = (error) => error instanceof AdminApiError && error.code === 'concurrency_conflict' ? 'Este contacto cambió desde otra sesión. Recarga para ver la versión actual.' : apiMessage(error);

export function LeadsGuard({ children, write = false }) {
  const { hasPermission } = useAdminAuth();
  return hasPermission(write ? 'leads.write' : 'leads.read') ? children : <Layout title="Acceso restringido"><div className="content"><p className="error">No tienes permisos para ver el módulo de leads.</p></div></Layout>;
}

export function StatusBadge({ status }) { return <em className={`leadBadge lead-${status}`}>{label(lifecycleStatusLabels, status)}</em>; }
function EmailBadge({ status, needsReview }) {
  return <span className="badgeGroup"><em className={`leadBadge email-${status}`}>{label(emailStatusLabels, status)}</em>{needsReview && <em className="leadBadge review" title="Correo dudoso: revisar antes de secuencias">Por revisar</em>}</span>;
}
function ConsentBadge({ contact }) {
  return <span className="badgeGroup"><em className={`leadBadge consent-${contact.consentStatus}`}>{label(consentStatusLabels, contact.consentStatus)}</em>{contact.marketingConsent && <em className="leadBadge consent-opted_in">Acepta información comercial</em>}{contact.isBlocked && <em className="leadBadge lead-do_not_contact">Bloqueado</em>}</span>;
}

export function Modal({ title, onClose, children }) {
  useEffect(() => { const onKey = (event) => { if (event.key === 'Escape') onClose(); }; window.addEventListener('keydown', onKey); return () => window.removeEventListener('keydown', onKey); }, [onClose]);
  return <div className="leadModalBackdrop" onMouseDown={(event) => { if (event.target === event.currentTarget) onClose(); }}><section className="leadModal formcard" role="dialog" aria-modal="true" aria-label={title}><h2>{title}</h2>{children}</section></div>;
}

export const Select = ({ value, onChange, labels, values, empty, ...rest }) => <select value={value ?? ''} onChange={(event) => onChange(event.target.value)} {...rest}>{empty !== undefined && <option value="">{empty}</option>}{(values ?? Object.keys(labels)).map((item) => <option key={item} value={item}>{label(labels, item)}</option>)}</select>;

export function Pagination({ page, pages, loading, onChange }) {
  return <div className="pagination"><button disabled={page <= 1 || loading} onClick={() => onChange(page - 1)}>Anterior</button><span>Página {page} de {pages}</span><button disabled={page >= pages || loading} onClick={() => onChange(page + 1)}>Siguiente</button></div>;
}

// Acciones rápidas (cambiar estado, registrar interacción, reasignar)

function StatusDialog({ contact, onClose, onSaved }) {
  const [detail, setDetail] = useState(null); const [status, setStatus] = useState(''); const [reason, setReason] = useState(''); const [nextStepAt, setNextStepAt] = useState(''); const [nextStepNote, setNextStepNote] = useState(''); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  useEffect(() => { leadsRepository.getContact(contact.id).then((value) => { setDetail(value); setStatus(value.allowedTransitions[0] ?? ''); }).catch((value) => setError(apiMessage(value))); }, [contact.id]);
  const save = async (event) => {
    event.preventDefault(); if (!detail || saving) return;
    if (statusesRequiringReason.has(status) && !reason.trim()) { setError('Indica el motivo del descarte.'); return; }
    setSaving(true); setError('');
    try { onSaved(await leadsRepository.changeStatus(detail.id, status, detail.rowVersion, reason, fromLocalInput(nextStepAt), nextStepNote)); }
    catch (value) { setError(conflictMessage(value)); } finally { setSaving(false); }
  };
  return <Modal title={`Cambiar estado · ${contact.displayName}`} onClose={onClose}>{!detail ? <p>{error || 'Cargando…'}</p> : !detail.allowedTransitions.length ? <p>Este contacto no admite más cambios de estado.</p> : <form className="fields" onSubmit={save}>
    <label className="full">Nuevo estado<Select value={status} onChange={setStatus} labels={lifecycleStatusLabels} values={detail.allowedTransitions}/></label>
    {statusesRequiringReason.has(status) && <label className="full">Motivo<input required value={reason} onChange={(event) => setReason(event.target.value)} maxLength={500}/></label>}
    {activeStatuses.has(status) && <><label>Próximo paso<input type="datetime-local" value={nextStepAt} onChange={(event) => setNextStepAt(event.target.value)}/></label><label>Nota del próximo paso<input value={nextStepNote} maxLength={500} onChange={(event) => setNextStepNote(event.target.value)}/></label><small className="full">Si no eliges fecha, queda en 2 días hábiles.</small></>}
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full"><button type="button" onClick={onClose}>Cancelar</button><button className="dark" disabled={saving}>{saving ? 'Guardando…' : 'Cambiar estado'}</button></div>
  </form>}</Modal>;
}

const blankInteraction = { channel: 'email', direction: 'outbound', outcome: 'sent', subject: '', content: '', occurredAt: '', nextStepAt: '', nextStepNote: '' };
function InteractionForm({ contactId, onSaved, onCancel }) {
  const [form, setForm] = useState(blankInteraction); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  const set = (key) => (value) => setForm((current) => ({ ...current, [key]: value?.target ? value.target.value : value }));
  const save = async (event) => {
    event.preventDefault(); if (saving) return; setSaving(true); setError('');
    try {
      const result = await leadsRepository.addInteraction(contactId, { channel: form.channel, direction: form.direction, outcome: form.outcome, subject: form.subject || null, content: form.content || null, occurredAt: fromLocalInput(form.occurredAt), nextStepAt: fromLocalInput(form.nextStepAt), nextStepNote: form.nextStepNote || null });
      setForm(blankInteraction); onSaved(result);
    } catch (value) { setError(apiMessage(value)); } finally { setSaving(false); }
  };
  return <form className="fields" onSubmit={save}>
    <label>Canal<Select value={form.channel} onChange={set('channel')} labels={channelLabels}/></label>
    <label>Dirección<Select value={form.direction} onChange={set('direction')} labels={directionLabels}/></label>
    <label>Resultado<Select value={form.outcome} onChange={set('outcome')} labels={outcomeLabels}/></label>
    <label>Fecha (opcional)<input type="datetime-local" value={form.occurredAt} onChange={set('occurredAt')}/></label>
    <label className="full">Asunto<input value={form.subject} maxLength={300} onChange={set('subject')}/></label>
    <label className="full">Detalle<textarea rows={3} value={form.content} onChange={set('content')}/></label>
    <label>Próximo paso<input type="datetime-local" value={form.nextStepAt} onChange={set('nextStepAt')}/></label>
    <label>Nota del próximo paso<input value={form.nextStepNote} maxLength={500} onChange={set('nextStepNote')}/></label>
    {form.outcome === 'unsubscribe_request' && <p className="leadWarning full"><AlertTriangle/>El contacto quedará bloqueado de forma permanente.</p>}
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full">{onCancel && <button type="button" onClick={onCancel}>Cancelar</button>}<button className="dark" disabled={saving}>{saving ? 'Guardando…' : 'Registrar interacción'}</button></div>
  </form>;
}

const DEFAULT_SENDER = 'contacto@apxtech.com.co';
const blankEmail = (eventId) => ({ subject: '', campaign: '', eventId: eventId ?? '', sentAt: '', sender: '', notes: '', nextStepAt: '', nextStepNote: '' });
const isDuplicateCampaign = (error) => error instanceof AdminApiError && error.code === 'duplicate_campaign_email';

/** Selector de evento que siempre muestra el evento actual, aunque no esté en las opciones (descartado o recién creado). */
function EventSelect({ value, onChange, events, current, empty = 'Sin evento' }) {
  const list = events ?? [];
  const extra = current && !list.some((item) => item.id === current.id) ? [{ id: current.id, name: current.name ?? 'Evento del contacto' }] : [];
  return <select value={value} onChange={onChange}><option value="">{empty}</option>{[...extra, ...list].map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select>;
}

/** Registrar un correo enviado: canal correo, saliente. Si ya hay uno de la misma campaña en 72 h, avisa y deja confirmar. */
function EmailForm({ contact, onSaved, onCancel }) {
  const { options } = useLeadOptions();
  const [form, setForm] = useState(() => blankEmail(contact.eventId)); const [error, setError] = useState(''); const [duplicate, setDuplicate] = useState(''); const [saving, setSaving] = useState(false);
  const set = (key) => (event) => { setForm((current) => ({ ...current, [key]: event.target.value })); setDuplicate(''); };
  const save = async (event, allowDuplicate = false) => {
    event?.preventDefault(); if (saving) return; setSaving(true); setError('');
    try {
      const result = await leadsRepository.addInteraction(contact.id, { channel: 'email', direction: 'outbound', outcome: 'sent', subject: form.subject, content: form.notes || null, occurredAt: fromLocalInput(form.sentAt),
        campaign: form.campaign || null, eventId: form.eventId || null, sender: form.sender || null, nextStepAt: fromLocalInput(form.nextStepAt), nextStepNote: form.nextStepNote || null, allowDuplicate });
      setDuplicate(''); onSaved(result);
    } catch (value) { if (isDuplicateCampaign(value)) setDuplicate(value.detail ?? 'Ya hay un correo de esta campaña en las últimas 72 horas.'); else setError(apiMessage(value)); } finally { setSaving(false); }
  };
  return <form className="fields" onSubmit={save}>
    <label className="full">Asunto<input required value={form.subject} maxLength={300} onChange={set('subject')}/></label>
    <label>Plantilla o campaña<input value={form.campaign} maxLength={200} placeholder="ANATO 2027 · correo 1" onChange={set('campaign')}/></label>
    <label>Evento<EventSelect value={form.eventId} onChange={set('eventId')} events={options?.events} current={contact.eventId ? { id: contact.eventId, name: contact.eventName } : null}/></label>
    <label>Fecha de envío<input type="datetime-local" value={form.sentAt} onChange={set('sentAt')}/><small className="muted">Vacío: ahora.</small></label>
    <label>Remitente<input type="email" value={form.sender} maxLength={320} placeholder={DEFAULT_SENDER} onChange={set('sender')}/></label>
    <label className="full">Notas (opcional)<textarea rows={2} value={form.notes} onChange={set('notes')}/></label>
    <label>Próximo paso<input type="datetime-local" value={form.nextStepAt} onChange={set('nextStepAt')}/></label>
    <label>Nota del próximo paso<input value={form.nextStepNote} maxLength={500} onChange={set('nextStepNote')}/></label>
    {contact.lifecycleStatus === 'new' && <small className="muted full">El contacto pasará de Nuevo a Contactado.</small>}
    {duplicate && <div className="leadWarning full" role="alert"><AlertTriangle/><span>{duplicate} <button type="button" className="linkButton" disabled={saving} onClick={() => save(null, true)}>Registrar de todas formas</button></span></div>}
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full">{onCancel && <button type="button" onClick={onCancel}>Cancelar</button>}<button className="dark" disabled={saving || !form.subject.trim()}><Send/>{saving ? 'Guardando…' : 'Registrar correo enviado'}</button></div>
  </form>;
}

function ReplyDialog({ contact, email, onClose, onSaved }) {
  const [form, setForm] = useState({ outcome: 'replied_positive', repliedAt: '', content: '', nextStepAt: '', nextStepNote: '' }); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  const set = (key) => (value) => setForm((current) => ({ ...current, [key]: value?.target ? value.target.value : value }));
  const save = async (event) => {
    event.preventDefault(); if (saving) return; setSaving(true); setError('');
    try { onSaved(await leadsRepository.markReply(contact.id, email.id, { outcome: form.outcome, repliedAt: fromLocalInput(form.repliedAt), content: form.content || null, nextStepAt: fromLocalInput(form.nextStepAt), nextStepNote: form.nextStepNote || null })); }
    catch (value) { setError(apiMessage(value)); } finally { setSaving(false); }
  };
  return <Modal title={`Marcar respuesta · ${email.subject ?? 'correo'}`} onClose={onClose}><form className="fields" onSubmit={save}>
    <label>Respuesta<Select value={form.outcome} onChange={set('outcome')} labels={outcomeLabels} values={replyOutcomes}/></label>
    <label>Fecha de la respuesta<input type="datetime-local" value={form.repliedAt} onChange={set('repliedAt')}/><small className="muted">Vacío: ahora.</small></label>
    <label className="full">Qué respondió<textarea rows={3} value={form.content} onChange={set('content')}/></label>
    {form.outcome !== 'unsubscribe_request' && <><label>Próximo paso<input type="datetime-local" value={form.nextStepAt} onChange={set('nextStepAt')}/></label><label>Nota del próximo paso<input value={form.nextStepNote} maxLength={500} onChange={set('nextStepNote')}/></label></>}
    {form.outcome === 'unsubscribe_request' ? <p className="leadWarning full"><AlertTriangle/>El contacto quedará bloqueado de forma permanente.</p> : <small className="muted full">El contacto pasará a Respondió (si no está en un estado más avanzado).</small>}
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full"><button type="button" onClick={onClose}>Cancelar</button><button className="dark" disabled={saving}>{saving ? 'Guardando…' : 'Marcar respuesta'}</button></div>
  </form></Modal>;
}

/** Marcar como contactados: registra el mismo correo enviado para los contactos elegidos. */
function BulkEmailDialog({ contacts, onClose, onDone }) {
  const { options } = useLeadOptions();
  const [form, setForm] = useState(() => blankEmail('')); const [result, setResult] = useState(null); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  const set = (key) => (event) => setForm((current) => ({ ...current, [key]: event.target.value }));
  const names = useMemo(() => Object.fromEntries(contacts.map((item) => [item.id, item.displayName])), [contacts]);
  const save = async (event) => {
    event.preventDefault(); if (saving) return; setSaving(true); setError('');
    try { setResult(await leadsRepository.bulkEmails(contacts.map((item) => item.id), { subject: form.subject, campaign: form.campaign || null, eventId: form.eventId || null, sentAt: fromLocalInput(form.sentAt), sender: form.sender || null, notes: form.notes || null })); }
    catch (value) { setError(value instanceof AdminApiError && value.fieldErrors ? Object.values(value.fieldErrors).flat().join(' ') : apiMessage(value)); } finally { setSaving(false); }
  };
  const close = () => { if (result?.created) onDone(); else onClose(); };
  return <Modal title={`Marcar como contactados (${contacts.length})`} onClose={close}>{result ? <div className="stack">
    <div className="stats importStats">{[['Registrados', result.created], ['Omitidos', result.skipped], ['Errores', result.errors]].map(([name, value]) => <article key={name}><small>{name}</small><b>{value}</b></article>)}</div>
    {result.items.some((item) => item.result !== 'created') && <div className="table bulkResultTable"><div className="tr th"><span>Contacto</span><span>Resultado</span><span>Motivo</span></div>{result.items.filter((item) => item.result !== 'created').map((item) => <div className="tr" key={item.contactId}><span>{names[item.contactId] ?? item.contactId}</span><span><em className={`leadBadge issue-${item.result === 'skipped' ? 'skipped' : 'error'}`}>{label(bulkResultLabels, item.result)}</em></span><span>{item.reason}</span></div>)}</div>}
    <div className="headerActions"><button className="dark" onClick={close}>Listo</button></div>
  </div> : <form className="fields" onSubmit={save}>
    <p className="muted full">Se registra un correo enviado en cada contacto. Los que estén en Nuevo pasan a Contactado; los demás conservan su estado. Se omiten los que pidieron no ser contactados, los que no tienen correo válido y los que ya recibieron esta campaña en las últimas 72 horas.</p>
    <label className="full">Asunto<input required value={form.subject} maxLength={300} onChange={set('subject')}/></label>
    <label>Plantilla o campaña<input value={form.campaign} maxLength={200} placeholder="ANATO 2027 · correo 1" onChange={set('campaign')}/></label>
    <label>Evento<select value={form.eventId} onChange={set('eventId')}><option value="">El de cada contacto</option>{options?.events.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
    <label>Fecha de envío<input type="datetime-local" value={form.sentAt} onChange={set('sentAt')}/><small className="muted">Vacío: ahora.</small></label>
    <label>Remitente<input type="email" value={form.sender} maxLength={320} placeholder={DEFAULT_SENDER} onChange={set('sender')}/></label>
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full"><button type="button" onClick={onClose}>Cancelar</button><button className="dark" disabled={saving || !form.subject.trim()}><Send/>{saving ? 'Registrando…' : `Registrar ${contacts.length} correos`}</button></div>
  </form>}</Modal>;
}

function ReassignDialog({ contact, owners, onClose, onSaved }) {
  const [ownerId, setOwnerId] = useState(contact.ownerId ?? owners[0]?.id ?? ''); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  const save = async (event) => { event.preventDefault(); setSaving(true); setError(''); try { onSaved(await leadsRepository.reassign(contact.id, ownerId, contact.rowVersion)); } catch (value) { setError(conflictMessage(value)); } finally { setSaving(false); } };
  return <Modal title={`Reasignar · ${contact.displayName}`} onClose={onClose}><form className="fields" onSubmit={save}>
    <label className="full">Responsable<select value={ownerId} onChange={(event) => setOwnerId(event.target.value)}>{owners.map((owner) => <option key={owner.id} value={owner.id}>{owner.displayName}</option>)}</select></label>
    {error && <p className="error full">{error}</p>}
    <div className="headerActions full"><button type="button" onClick={onClose}>Cancelar</button><button className="dark" disabled={saving || !ownerId}>{saving ? 'Guardando…' : 'Reasignar'}</button></div>
  </form></Modal>;
}

/** Diálogos de las acciones rápidas, compartidos por la lista, el tablero y Mis pendientes. */
function useQuickActions(onChanged) {
  const { options } = useLeadOptions(); const [action, setAction] = useState(null);
  const close = useCallback(() => setAction(null), []);
  const done = () => { setAction(null); onChanged(); };
  const dialog = !action ? null
    : action.type === 'status' ? <StatusDialog contact={action.contact} onClose={close} onSaved={done}/>
    : action.type === 'reassign' ? <ReassignDialog contact={action.contact} owners={options?.owners ?? []} onClose={close} onSaved={done}/>
    : <Modal title={`Registrar interacción · ${action.contact.displayName}`} onClose={close}><InteractionForm contactId={action.contact.id} onSaved={done} onCancel={close}/></Modal>;
  return { open: (type, contact) => setAction({ type, contact }), dialog };
}

function QuickActions({ contact, open }) {
  const { hasPermission } = useAdminAuth(); if (!hasPermission('leads.write')) return null;
  return <span className="actions" onClick={(event) => event.stopPropagation()}>
    <button title="Cambiar estado" onClick={() => open('status', contact)}><Edit3/></button>
    <button title="Registrar interacción" onClick={() => open('interaction', contact)}><MessageSquarePlus/></button>
    <button title="Reasignar" onClick={() => open('reassign', contact)}><UserRoundCog/></button>
  </span>;
}

// Lista

const defaultFilters = { search: '', status: '', ownerId: '', segmentId: '', eventId: '', sourceId: '', needsReview: false, overdue: false, sort: 'newest' };
const filterQuery = (filters) => ({ ...filters, needsReview: filters.needsReview || undefined, overdue: filters.overdue || undefined });

function LeadFilters({ filters, setFilters, options, withStatus = true, withSort = true }) {
  const set = (key) => (value) => setFilters((current) => ({ ...current, [key]: value }));
  return <div className="tabletools leadFilters">
    <label><Search/><input placeholder="Nombre, correo, teléfono, cargo o empresa" value={filters.search} onChange={(event) => set('search')(event.target.value)}/></label>
    {withStatus && <Select value={filters.status} onChange={set('status')} labels={lifecycleStatusLabels} values={lifecycleStatusOrder} empty="Todos los estados"/>}
    <select value={filters.ownerId} onChange={(event) => set('ownerId')(event.target.value)}><option value="">Todos los responsables</option>{options?.owners.map((item) => <option key={item.id} value={item.id}>{item.displayName}</option>)}</select>
    <select value={filters.sourceId} onChange={(event) => set('sourceId')(event.target.value)}><option value="">Todas las fuentes</option>{options?.sources.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select>
    {!!options?.segments.length && <select value={filters.segmentId} onChange={(event) => set('segmentId')(event.target.value)}><option value="">Todos los segmentos</option>{options.segments.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select>}
    {!!options?.events.length && <select value={filters.eventId} onChange={(event) => set('eventId')(event.target.value)}><option value="">Todos los eventos</option>{options.events.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select>}
    <label className="checkFilter"><input type="checkbox" checked={filters.needsReview} onChange={(event) => set('needsReview')(event.target.checked)}/>Por revisar</label>
    <label className="checkFilter"><input type="checkbox" checked={filters.overdue} onChange={(event) => set('overdue')(event.target.checked)}/>Vencidos</label>
    {withSort && <select value={filters.sort} onChange={(event) => set('sort')(event.target.value)}><option value="newest">Más recientes</option><option value="oldest">Más antiguos</option><option value="score">Mayor puntaje</option><option value="next_step">Próximo paso</option><option value="last_contact">Último contacto</option><option value="name">Nombre</option></select>}
  </div>;
}

function LeadsHeaderActions({ view }) {
  const { hasPermission } = useAdminAuth();
  return <div className="headerActions"><Link className={view === 'list' ? 'viewToggle active' : 'viewToggle'} to="/leads"><List/>Lista</Link><Link className={view === 'board' ? 'viewToggle active' : 'viewToggle'} to="/leads/tablero"><LayoutGrid/>Tablero</Link>{hasPermission('leads.write') && <Link className="dark" to="/leads/nuevo"><Plus/>Nuevo contacto</Link>}</div>;
}

function NextStepCell({ item }) {
  if (!item.nextStepAt) return <span>—</span>;
  return <span className={item.isOverdue ? 'overdue' : ''} title={item.nextStepNote ?? ''}>{dateTime(item.nextStepAt)}{item.isOverdue && <small> · vencido</small>}</span>;
}

function LeadsList() {
  const navigate = useNavigate(); const location = useLocation(); const { options } = useLeadOptions(); const { hasPermission } = useAdminAuth(); const canWrite = hasPermission('leads.write');
  // /leads?eventId=… llega desde el detalle de un evento.
  const [filters, setFiltersState] = useState(() => ({ ...defaultFilters, eventId: new URLSearchParams(location.search).get('eventId') ?? '' })); const [page, setPage] = useState(1); const [result, setResult] = useState(null); const [loading, setLoading] = useState(true); const [error, setError] = useState(''); const [refresh, setRefresh] = useState(0);
  const [selected, setSelected] = useState({}); const [bulkOpen, setBulkOpen] = useState(false); const [notice, setNotice] = useState('');
  const quick = useQuickActions(() => setRefresh((value) => value + 1));
  const chosen = Object.values(selected);
  const toggle = (item) => setSelected((current) => { const next = { ...current }; if (next[item.id]) delete next[item.id]; else next[item.id] = item; return next; });
  const pageItems = result?.items ?? []; const allOnPage = pageItems.length > 0 && pageItems.every((item) => selected[item.id]);
  const togglePage = () => setSelected((current) => { const next = { ...current }; for (const item of pageItems) { if (allOnPage) delete next[item.id]; else next[item.id] = item; } return next; });
  const setFilters = (update) => { setFiltersState(update); setPage(1); };
  useEffect(() => {
    let active = true;
    const timer = setTimeout(() => { setLoading(true); leadsRepository.getContacts({ ...filterQuery(filters), page, pageSize: 25 }).then((value) => { if (active) { setResult(value); setError(''); } }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); }); }, 250);
    return () => { active = false; clearTimeout(timer); };
  }, [filters, page, refresh]);
  return <Layout title="Leads" action={<LeadsHeaderActions view="list"/>}><div className="content">
    {error && <p className="error">{error}</p>}{notice && <p className="notice">{notice}</p>}
    <LeadFilters filters={filters} setFilters={setFilters} options={options}/>
    {canWrite && chosen.length > 0 && <div className="bulkBar" role="region" aria-label="Acciones sobre la selección"><b>{chosen.length} seleccionado{chosen.length === 1 ? '' : 's'}</b><button className="dark" onClick={() => setBulkOpen(true)}><Mail/>Marcar como contactados</button><button onClick={() => setSelected({})}>Quitar selección</button></div>}
    <div className={canWrite ? 'table leadsTable selectable' : 'table leadsTable'}><div className="tr th">{canWrite && <span><input type="checkbox" aria-label="Seleccionar la página" checked={allOnPage} onChange={togglePage}/></span>}<span>Contacto</span><span>Empresa</span><span>Estado</span><span>Correo</span><span>Puntaje</span><span>Responsable</span><span>Próximo paso</span><span>Acciones</span></div>
      {loading && !result ? <p className="tableState">Cargando leads…</p> : !result?.items.length ? <p className="tableState">No hay contactos para estos filtros.</p> : result.items.map((item) => <div className={selected[item.id] ? 'tr requestRow selected' : 'tr requestRow'} role="link" tabIndex={0} key={item.id} onClick={() => navigate(`/leads/${item.id}`)} onKeyDown={(event) => { if (event.key === 'Enter') navigate(`/leads/${item.id}`); }}>
        {canWrite && <span onClick={(event) => event.stopPropagation()} onKeyDown={(event) => event.stopPropagation()}><input type="checkbox" aria-label={`Seleccionar a ${item.displayName}`} checked={!!selected[item.id]} onChange={() => toggle(item)}/></span>}
        <span><b>{item.displayName}</b><small className="muted">{item.jobTitle || item.email || item.phone}</small></span>
        <span>{item.companyName || '—'}</span>
        <span><StatusBadge status={item.lifecycleStatus}/></span>
        <span><EmailBadge status={item.emailStatus} needsReview={item.needsReview}/></span>
        <span>{item.leadScore}</span>
        <span>{item.ownerName || 'Sin asignar'}</span>
        <NextStepCell item={item}/>
        <QuickActions contact={item} open={quick.open}/>
      </div>)}
    </div>
    {result && <Pagination page={page} pages={Math.max(result.totalPages, 1)} loading={loading} onChange={setPage}/>}
    {result && <p className="muted">{result.totalItems} contactos{chosen.length ? ` · la selección se mantiene al cambiar de página` : ''}</p>}
    {bulkOpen && <BulkEmailDialog contacts={chosen} onClose={() => setBulkOpen(false)} onDone={() => { setBulkOpen(false); setSelected({}); setNotice('Correos registrados.'); setRefresh((value) => value + 1); }}/>}
    {quick.dialog}
  </div></Layout>;
}

// Tablero kanban

const BOARD_PAGE = 50;
function LeadsBoard() {
  const navigate = useNavigate(); const { options } = useLeadOptions(); const { hasPermission } = useAdminAuth(); const canWrite = hasPermission('leads.write');
  const [filters, setFilters] = useState(defaultFilters); const [columns, setColumns] = useState({}); const [loading, setLoading] = useState(true); const [error, setError] = useState(''); const [notice, setNotice] = useState('');
  const [dragging, setDragging] = useState(null); const [over, setOver] = useState(''); const [pendingMove, setPendingMove] = useState(null); const [refresh, setRefresh] = useState(0);
  const quick = useQuickActions(() => setRefresh((value) => value + 1));
  useEffect(() => {
    let active = true;
    const timer = setTimeout(() => {
      setLoading(true);
      Promise.all(lifecycleStatusOrder.map((status) => leadsRepository.getContacts({ ...filterQuery(filters), status, sort: 'next_step', pageSize: BOARD_PAGE }).then((value) => [status, value])))
        .then((entries) => { if (active) { setColumns(Object.fromEntries(entries)); setError(''); } })
        .catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); });
    }, 250);
    return () => { active = false; clearTimeout(timer); };
  }, [filters, refresh]);

  const move = async (contact, to, reason) => {
    setError(''); setNotice('');
    try { await leadsRepository.changeStatus(contact.id, to, contact.rowVersion, reason); setNotice(`${contact.displayName} pasó a ${label(lifecycleStatusLabels, to)}.`); }
    catch (value) { setError(conflictMessage(value)); }
    setRefresh((value) => value + 1);
  };
  // Al arrastrar cerca de los bordes, el tablero se desplaza para llegar a las columnas que no se ven.
  const autoScroll = (event) => {
    if (!dragging) return;
    const board = event.currentTarget; const { left, right } = board.getBoundingClientRect(); const edge = 80;
    if (event.clientX > right - edge) board.scrollLeft += 24; else if (event.clientX < left + edge) board.scrollLeft -= 24;
  };
  const drop = (to) => {
    setOver(''); const contact = dragging; setDragging(null);
    if (!contact || contact.lifecycleStatus === to) return;
    if (statusesRequiringReason.has(to)) { setPendingMove({ contact, to, reason: '' }); return; }
    void move(contact, to);
  };

  return <Layout title="Tablero de leads" action={<LeadsHeaderActions view="board"/>}><div className="content">
    {error && <p className="error">{error}</p>}{notice && <p className="notice">{notice}</p>}
    <LeadFilters filters={filters} setFilters={setFilters} options={options} withStatus={false} withSort={false}/>
    {canWrite && <p className="muted">Arrastra una tarjeta a otra columna para cambiar su estado. Si la transición no es válida, verás el motivo.</p>}
    <div className={loading ? 'leadBoard loading' : 'leadBoard'} onDragOver={(event) => autoScroll(event)}>{lifecycleStatusOrder.map((status) => { const column = columns[status]; return <section key={status} className={over === status ? 'boardColumn over' : 'boardColumn'}
      onDragOver={(event) => { if (!dragging) return; event.preventDefault(); setOver(status); }} onDragLeave={() => setOver((current) => current === status ? '' : current)} onDrop={(event) => { event.preventDefault(); drop(status); }}>
      <div className="boardHead"><StatusBadge status={status}/><span>{column?.totalItems ?? '…'}</span></div>
      {column?.items.map((item) => <article key={item.id} className={item.isOverdue ? 'boardCard overdueCard' : 'boardCard'} draggable={canWrite} onDragStart={(event) => { event.dataTransfer.effectAllowed = 'move'; event.dataTransfer.setData('text/plain', item.id); setDragging(item); }} onDragEnd={() => { setDragging(null); setOver(''); }}>
        <button className="boardCardMain" onClick={() => navigate(`/leads/${item.id}`)}><b>{item.displayName}</b><small>{item.companyName || item.email || '—'}</small><small>{item.ownerName || 'Sin asignar'} · {item.leadScore} pts</small>{item.nextStepAt && <small className={item.isOverdue ? 'overdue' : ''}><CalendarClock/>{dateTime(item.nextStepAt)}</small>}</button>
        <QuickActions contact={item} open={quick.open}/>
      </article>)}
      {column && column.totalItems > column.items.length && <p className="muted">y {column.totalItems - column.items.length} más; usa la lista o los filtros.</p>}
    </section>; })}</div>
    {pendingMove && <Modal title={`Descartar · ${pendingMove.contact.displayName}`} onClose={() => setPendingMove(null)}><form className="fields" onSubmit={(event) => { event.preventDefault(); const { contact, to, reason } = pendingMove; setPendingMove(null); void move(contact, to, reason); }}>
      <label className="full">Motivo del descarte<input autoFocus required maxLength={500} value={pendingMove.reason} onChange={(event) => setPendingMove({ ...pendingMove, reason: event.target.value })}/></label>
      <div className="headerActions full"><button type="button" onClick={() => setPendingMove(null)}>Cancelar</button><button className="dark">Descartar</button></div>
    </form></Modal>}
    {quick.dialog}
  </div></Layout>;
}

// Detalle del contacto

export function Field({ title, children }) { return <><dt>{title}</dt><dd>{children ?? '—'}</dd></>; }

function NextStepEditor({ contact, onSaved }) {
  const [at, setAt] = useState(toLocalInput(contact.nextStepAt)); const [note, setNote] = useState(contact.nextStepNote ?? ''); const [error, setError] = useState(''); const [saving, setSaving] = useState(false);
  const save = async (event) => {
    event.preventDefault(); if (!at) { setError('Un contacto activo necesita fecha de próximo paso.'); return; }
    setSaving(true); setError('');
    try { onSaved(await leadsRepository.setNextStep(contact.id, fromLocalInput(at), note || null, contact.rowVersion)); } catch (value) { setError(conflictMessage(value)); } finally { setSaving(false); }
  };
  const changed = at !== toLocalInput(contact.nextStepAt) || note !== (contact.nextStepNote ?? '');
  return <form className="nextStepEditor" onSubmit={save}>
    <label>Fecha<input type="datetime-local" required value={at} onChange={(event) => setAt(event.target.value)}/></label>
    <label>Qué hay que hacer<input value={note} maxLength={500} onChange={(event) => setNote(event.target.value)}/></label>
    {error && <p className="error">{error}</p>}
    <button className="dark" disabled={saving || !changed}>{saving ? 'Guardando…' : 'Guardar próximo paso'}</button>
  </form>;
}

/** Interacciones de la más reciente a la más antigua. Los correos enviados sin respuesta se pueden marcar como respondidos. */
function InteractionTimeline({ contact, canWrite, onReply }) {
  const replied = useMemo(() => new Set(contact.interactions.map((item) => item.inReplyToId).filter(Boolean)), [contact.interactions]);
  const byId = useMemo(() => Object.fromEntries(contact.interactions.map((item) => [item.id, item])), [contact.interactions]);
  if (!contact.interactions.length) return <p className="muted">Aún no hay interacciones.</p>;
  return <ol className="timeline">{contact.interactions.map((item) => {
    const isSentEmail = item.channel === 'email' && item.direction === 'outbound';
    return <li key={item.id} className={`timeline-${item.direction}`}>
      <b>{item.channel === 'email' ? <Mail/> : null}{label(channelLabels, item.channel)} · {label(directionLabels, item.direction)} · {label(outcomeLabels, item.outcome)}</b>
      <small>{dateTime(item.occurredAt)} · {item.userName ?? item.createdByAgent ?? label(actorTypeLabels, item.createdByType)}{item.sender ? ` · desde ${item.sender}` : ''}</small>
      {item.subject && <span>{item.subject}</span>}
      {(item.campaign || item.eventName) && <small className="muted">{[item.campaign && `Campaña: ${item.campaign}`, item.eventName && `Evento: ${item.eventName}`].filter(Boolean).join(' · ')}</small>}
      {item.inReplyToId && <small className="muted"><CornerDownLeft/> Respuesta a «{byId[item.inReplyToId]?.subject ?? 'correo'}»</small>}
      {item.content && <p>{item.content}</p>}
      {isSentEmail && (replied.has(item.id) ? <small className="repliedTag">Respondido</small> : canWrite && !contact.isBlocked && <button className="linkButton" onClick={() => onReply(item)}><CornerDownLeft/>Marcar respuesta</button>)}
    </li>;
  })}</ol>;
}

function ContactDetailPage() {
  const { id } = useParams(); const navigate = useNavigate(); const { hasPermission } = useAdminAuth(); const canWrite = hasPermission('leads.write'); const { options } = useLeadOptions();
  const [contact, setContact] = useState(null); const [loading, setLoading] = useState(true); const [error, setError] = useState(''); const [notice, setNotice] = useState(''); const [dialog, setDialog] = useState(''); const [replyTo, setReplyTo] = useState(null);
  useEffect(() => { let active = true; leadsRepository.getContact(id).then((value) => { if (active) { setContact(value); setError(''); } }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); }); return () => { active = false; }; }, [id]);
  const updated = (value, message) => { setContact(value.contact ?? value); setDialog(''); setReplyTo(null); setNotice(message); };
  const remove = async () => {
    if (!confirm('¿Eliminar este contacto? Dejará de aparecer en las listas.')) return;
    try { await leadsRepository.deleteContact(contact.id, contact.rowVersion); navigate('/leads'); } catch (value) { setError(conflictMessage(value)); }
  };
  if (loading) return <Layout title="Contacto"><div className="content">Cargando contacto…</div></Layout>;
  if (!contact) return <Layout title="Contacto"><div className="content"><p className="error">{error || 'Contacto no encontrado.'}</p><Link to="/leads">Volver a leads</Link></div></Layout>;
  const source = options?.sources.find((item) => item.id === contact.sourceId)?.name ?? contact.sourceName;
  const segment = options?.segments.find((item) => item.id === contact.segmentId)?.name;
  return <Layout title={contact.displayName} action={<div className="headerActions"><Link className="viewToggle" to="/leads"><ArrowLeft/>Leads</Link>{canWrite && <>{!contact.isBlocked && <button onClick={() => setDialog('email')}><Mail/>Registrar correo enviado</button>}<button onClick={() => setDialog('reassign')}>Reasignar</button><button disabled={!contact.allowedTransitions.length} onClick={() => setDialog('status')}>Cambiar estado</button><Link className="dark" to={`/leads/${contact.id}/editar`}><Edit3/>Editar</Link></>}</div>}><div className="content leadDetail">
    {error && <p className="error">{error}</p>}{notice && <p className="notice">{notice}</p>}
    <section className="formcard leadSummary"><div className="badgeGroup"><StatusBadge status={contact.lifecycleStatus}/><EmailBadge status={contact.emailStatus} needsReview={contact.needsReview}/><ConsentBadge contact={contact}/></div><div className="leadNumbers"><span><b>{contact.leadScore}</b><small>puntaje</small></span><span><b>{contact.attemptsCount}</b><small>intentos</small></span><span><b>{dateOnly(contact.lastContactAt)}</b><small>último contacto</small></span><span><b>{dateOnly(contact.lastReplyAt)}</b><small>última respuesta</small></span></div>{contact.discardReason && <p className="muted">Motivo del descarte: {contact.discardReason}</p>}</section>
    <div className="requestColumns">
      <section className="formcard requestDetail"><h2>Datos</h2><dl>
        <Field title="Correo">{contact.email && <a href={`mailto:${contact.email}`}>{contact.email}</a>}</Field>
        <Field title="Teléfono">{contact.phone && <><a href={`tel:${contact.phone}`}>{contact.phone}</a>{contact.hasWhatsapp && ' · WhatsApp'}{contact.whatsappOptIn && ' (autorizado)'}</>}</Field>
        <Field title="Cargo">{contact.jobTitle}</Field>
        <Field title="Área">{label(departmentLabels, contact.department)}</Field>
        <Field title="Seniority">{label(seniorityLabels, contact.seniority)}</Field>
        <Field title="Rol en la decisión">{label(decisionRoleLabels, contact.decisionRole)}</Field>
        <Field title="LinkedIn">{contact.linkedinUrl && <a href={contact.linkedinUrl} target="_blank" rel="noreferrer noopener">Ver perfil</a>}</Field>
        <Field title="Confianza Hunter">{contact.hunterConfidence != null ? `${contact.hunterConfidence}%` : null}</Field>
        <Field title="Responsable">{contact.ownerName ?? 'Sin asignar'}</Field>
        <Field title="Fuente">{source}</Field>
        <Field title="Segmento">{segment}</Field>
        <Field title="Evento">{contact.eventId && <Link to={`/eventos/${contact.eventId}`}>{contact.eventName ?? 'Ver evento'}</Link>}</Field>
        <Field title="Consentimiento">{label(consentStatusLabels, contact.consentStatus)}{contact.consentSource && <small className="muted"> · {contact.consentSource}</small>}</Field>
        <Field title="Info comercial">{contact.marketingConsent ? `Aceptó (${dateOnly(contact.marketingConsentAt)})` : 'No ha aceptado'}</Field>
        {!!contact.tags.length && <Field title="Etiquetas">{contact.tags.join(', ')}</Field>}
        <Field title="Creado">{dateTime(contact.createdAt)}</Field>
      </dl>{contact.notes && <p className="leadNotes">{contact.notes}</p>}</section>
      <div className="stack">
        <section className="formcard requestDetail"><h2>Empresa</h2>{contact.company ? <dl>
          <Field title="Nombre"><Link to={`/empresas/${contact.company.id}`}>{contact.company.name}</Link></Field>
          <Field title="Dominio">{contact.company.domain}</Field>
          <Field title="Sector">{label(industryLabels, contact.company.industry)}</Field>
          <Field title="Tamaño">{label(sizeRangeLabels, contact.company.sizeRange)}</Field>
          <Field title="Ajuste ICP">{label(icpFitLabels, contact.company.icpFit)}</Field>
        </dl> : <p className="muted">Sin empresa asociada.</p>}</section>
        <section className="formcard"><h2>Próximo paso</h2>{!activeStatuses.has(contact.lifecycleStatus) ? <p className="muted">El contacto no está en un estado activo.</p> : canWrite ? <>{contact.isOverdue && <p className="leadWarning"><AlertTriangle/>Vencido</p>}<NextStepEditor key={`${contact.nextStepAt}|${contact.nextStepNote}`} contact={contact} onSaved={(value) => updated(value, 'Próximo paso actualizado.')}/></> : <p>{dateTime(contact.nextStepAt)} · {contact.nextStepNote}</p>}</section>
      </div>
    </div>
    {canWrite && !contact.isBlocked && <section className="formcard"><h2>Registrar interacción</h2><InteractionForm contactId={contact.id} onSaved={(result) => updated(result, result.created ? (result.opportunityId ? 'Interacción registrada y oportunidad creada.' : 'Interacción registrada.') : 'Esa interacción ya estaba registrada.')}/></section>}
    <div className="requestColumns">
      <section className="formcard"><h2>Línea de tiempo</h2><InteractionTimeline contact={contact} canWrite={canWrite} onReply={setReplyTo}/></section>
      <div className="stack">
        <section className="formcard"><h2>Oportunidades</h2>{!contact.opportunities.length ? <p className="muted">Sin oportunidades. Se crea una al registrar una reunión agendada.</p> : contact.opportunities.map((item) => <div className="historyRow" key={item.id}><b>{item.title}</b><span>{label(opportunityStageLabels, item.stage)}</span><small>{item.estimatedValue != null ? new Intl.NumberFormat('es-CO', { style: 'currency', currency: item.currency, maximumFractionDigits: 0 }).format(item.estimatedValue) : 'Sin valor estimado'} · {dateOnly(item.createdAt)}</small></div>)}</section>
        <section className="formcard"><h2>Historial de estados</h2>{contact.statusHistory.map((item) => <div className="historyRow" key={item.id}><b>{item.fromStatus ? `${label(lifecycleStatusLabels, item.fromStatus)} → ` : ''}{label(lifecycleStatusLabels, item.toStatus)}</b><span>{dateTime(item.changedAt)}</span><small>{item.changedByUserName ?? item.changedByAgent ?? label(actorTypeLabels, item.changedByType)}{item.reason ? ` · ${item.reason}` : ''}</small></div>)}</section>
      </div>
    </div>
    {canWrite && <p><button className="dangerLink" onClick={remove}><Trash2/>Eliminar contacto</button></p>}
    {dialog === 'email' && <Modal title={`Registrar correo enviado · ${contact.displayName}`} onClose={() => setDialog('')}><EmailForm contact={contact} onCancel={() => setDialog('')} onSaved={(result) => updated(result, result.contact.lifecycleStatus !== contact.lifecycleStatus ? `Correo registrado. El contacto pasó a ${label(lifecycleStatusLabels, result.contact.lifecycleStatus)}.` : 'Correo registrado.')}/></Modal>}
    {replyTo && <ReplyDialog contact={contact} email={replyTo} onClose={() => setReplyTo(null)} onSaved={(result) => updated(result, 'Respuesta registrada.')}/>}
    {dialog === 'status' && <StatusDialog contact={contact} onClose={() => setDialog('')} onSaved={(value) => updated(value, 'Estado actualizado.')}/>}
    {dialog === 'reassign' && <ReassignDialog contact={contact} owners={options?.owners ?? []} onClose={() => setDialog('')} onSaved={(value) => updated(value, 'Responsable actualizado.')}/>}
  </div></Layout>;
}

// Formulario de contacto

const blankContact = { firstName: '', lastName: '', jobTitle: '', department: '', seniority: 'unknown', decisionRole: 'unknown', email: '', emailStatus: 'not_verified', hunterConfidence: '', phone: '', hasWhatsapp: false, whatsappOptIn: false, linkedinUrl: '', companyId: null, companyName: '', companyDomain: '', consentStatus: 'unknown', consentSource: '', sourceId: '', segmentId: '', eventId: '', ownerId: '', nextStepAt: null, nextStepNote: '', tags: [], notes: '', marketingConsent: false };
/** Del detalle al estado del formulario: los null pasan a los valores vacíos del formulario. */
const toFormState = (input) => Object.fromEntries(Object.entries({ ...blankContact, ...input }).map(([key, value]) => [key, value === null && key !== 'companyId' && key !== 'nextStepAt' ? blankContact[key] ?? '' : value]));
/** Del formulario a la API: los textos vacíos pasan a null. */
const toApiInput = (form) => Object.fromEntries(Object.entries(form).map(([key, value]) => [key, typeof value === 'string' && value.trim() === '' ? null : value]));

function useDebounced(value, delay = 350) { const [debounced, setDebounced] = useState(value); useEffect(() => { const timer = setTimeout(() => setDebounced(value), delay); return () => clearTimeout(timer); }, [value, delay]); return debounced; }
const cleanDomain = (value) => value.trim().toLowerCase().replace(/^https?:\/\//, '').replace(/^www\./, '').split('/')[0];

function CompanyPicker({ form, setForm }) {
  const [open, setOpen] = useState(false); const [results, setResults] = useState([]); const [domainMatch, setDomainMatch] = useState(null);
  const search = useDebounced(form.companyName ?? ''); const domain = useDebounced(cleanDomain(form.companyDomain ?? ''));
  useEffect(() => { let active = true; const term = search.trim(); (open && term.length >= 2 ? leadsRepository.getCompanies({ search: term, pageSize: 6 }).then((value) => value.items) : Promise.resolve([])).then((items) => { if (active) setResults(items); }).catch(() => {}); return () => { active = false; }; }, [search, open]);
  useEffect(() => { let active = true; (form.companyId || !domain.includes('.') ? Promise.resolve(null) : leadsRepository.getCompanies({ search: domain, pageSize: 5 }).then((value) => value.items.find((item) => item.domain === domain) ?? null)).then((match) => { if (active) setDomainMatch(match); }).catch(() => {}); return () => { active = false; }; }, [domain, form.companyId]);
  const choose = (company) => { setForm((current) => ({ ...current, companyId: company.id, companyName: company.name, companyDomain: company.domain ?? '' })); setOpen(false); };
  if (form.companyId) return <div className="full companyChosen"><span>Empresa: <b>{form.companyName || 'Empresa asociada'}</b>{form.companyDomain && <small className="muted"> · {form.companyDomain}</small>}</span><button type="button" onClick={() => setForm((current) => ({ ...current, companyId: null, companyName: '', companyDomain: '' }))}>Cambiar</button></div>;
  return <>
    <label className="companyPicker">Empresa (busca por nombre o dominio)<input value={form.companyName ?? ''} placeholder="Escribe para buscar o crear" maxLength={200} onFocus={() => setOpen(true)} onBlur={() => setTimeout(() => setOpen(false), 150)} onChange={(event) => { setOpen(true); setForm((current) => ({ ...current, companyName: event.target.value })); }}/>
      {open && !!results.length && <ul className="suggestions">{results.map((item) => <li key={item.id}><button type="button" onMouseDown={(event) => event.preventDefault()} onClick={() => choose(item)}><b>{item.name}</b><small>{item.domain ?? 'sin dominio'} · {item.contactCount} contactos</small></button></li>)}</ul>}
    </label>
    <label>Dominio de la empresa<input placeholder="empresa.com" maxLength={255} value={form.companyDomain ?? ''} onChange={(event) => setForm((current) => ({ ...current, companyDomain: event.target.value }))}/>
      {domainMatch ? <small className="leadWarning">Ya existe <b>{domainMatch.name}</b> con ese dominio. <button type="button" className="linkButton" onClick={() => choose(domainMatch)}>Usar esa empresa</button></small>
        : form.companyName ? <small className="muted">Si no la eliges de la lista, se crea una empresa nueva (o se asocia a la existente con el mismo dominio).</small> : null}
    </label>
  </>;
}

function ContactFormPage() {
  const { id } = useParams(); const isNew = !id; const navigate = useNavigate(); const { options } = useLeadOptions();
  const [form, setForm] = useState(blankContact); const [detail, setDetail] = useState(null); const [loading, setLoading] = useState(!isNew); const [saving, setSaving] = useState(false); const [error, setError] = useState(''); const [fieldErrors, setFieldErrors] = useState({}); const [duplicate, setDuplicate] = useState(null);
  useEffect(() => { if (isNew) return; let active = true; leadsRepository.getContact(id).then((value) => { if (!active) return; setDetail(value); setForm(toFormState({ ...toContactInput(value), companyName: value.company?.name ?? '', companyDomain: value.company?.domain ?? '' })); }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); }); return () => { active = false; }; }, [id, isNew]);
  const email = useDebounced((form.email ?? '').trim());
  useEffect(() => { let active = true; (email.includes('@') ? leadsRepository.findByEmail(email, id) : Promise.resolve(null)).then((value) => { if (active) setDuplicate(value); }).catch(() => {}); return () => { active = false; }; }, [email, id]);
  const set = (key) => (value) => setForm((current) => ({ ...current, [key]: value?.target ? (value.target.type === 'checkbox' ? value.target.checked : value.target.value) : value }));
  const needsNextStep = activeStatuses.has(detail?.lifecycleStatus ?? 'new');
  const err = (key) => fieldErrors[key]?.[0] && <small className="error">{fieldErrors[key][0]}</small>;
  const save = async (event) => {
    event.preventDefault(); if (saving) return;
    if (needsNextStep && !form.nextStepAt) { setFieldErrors({ nextStepAt: ['Un contacto activo necesita próximo paso.'] }); setError('Revisa los campos marcados.'); return; }
    if (duplicate) { setError('Ya existe un contacto con ese correo.'); return; }
    setSaving(true); setError(''); setFieldErrors({});
    const input = toApiInput({ ...form, companyName: form.companyId ? null : form.companyName, companyDomain: form.companyId ? null : form.companyDomain, hunterConfidence: form.hunterConfidence === '' || form.hunterConfidence == null ? null : Number(form.hunterConfidence) });
    try {
      const saved = isNew ? await leadsRepository.createContact(input) : await leadsRepository.updateContact(id, input, detail.rowVersion);
      navigate(`/leads/${saved.id}`);
    } catch (value) {
      if (value instanceof AdminApiError) { setFieldErrors(value.fieldErrors ?? {}); setError(value.code === 'contact_email_exists' ? 'Ya existe un contacto con ese correo.' : conflictMessage(value)); } else setError(apiMessage(value));
    } finally { setSaving(false); }
  };
  if (loading) return <Layout title="Contacto"><div className="content">Cargando…</div></Layout>;
  if (!isNew && !detail) return <Layout title="Contacto"><div className="content"><p className="error">{error || 'Contacto no encontrado.'}</p></div></Layout>;
  return <Layout title={isNew ? 'Nuevo contacto' : `Editar · ${detail.displayName}`} action={<div className="headerActions"><button onClick={() => navigate(isNew ? '/leads' : `/leads/${id}`)}>Cancelar</button><button className="dark" form="contactForm" disabled={saving || !!duplicate} title={duplicate ? 'Ya existe un contacto con ese correo' : ''}>{saving ? 'Guardando…' : 'Guardar'}</button></div>}><div className="content editor">
    {error && <p className="error">{error}</p>}
    <form id="contactForm" onSubmit={save} className="stack">
      <section className="formcard"><h2>Persona</h2><div className="fields">
        <label>Nombre<input value={form.firstName} maxLength={120} onChange={set('firstName')}/>{err('firstName')}</label>
        <label>Apellido<input value={form.lastName} maxLength={120} onChange={set('lastName')}/></label>
        <label>Correo<input type="email" value={form.email} maxLength={320} onChange={set('email')}/>{err('email')}{duplicate && <small className="leadWarning">Ya existe un contacto con este correo: <Link to={`/leads/${duplicate.id}`}>{duplicate.displayName}</Link></small>}</label>
        <label>Estado del correo<Select value={form.emailStatus} onChange={set('emailStatus')} labels={emailStatusLabels}/></label>
        <label>Teléfono<input value={form.phone} maxLength={50} placeholder="+57 300 000 0000" onChange={set('phone')}/>{err('phone')}</label>
        <label>Confianza Hunter (0-100)<input type="number" min="0" max="100" value={form.hunterConfidence} onChange={set('hunterConfidence')}/>{err('hunterConfidence')}</label>
        <label className="checkFilter"><input type="checkbox" checked={form.hasWhatsapp} onChange={set('hasWhatsapp')}/>Tiene WhatsApp</label>
        <label className="checkFilter"><input type="checkbox" disabled={!form.hasWhatsapp} checked={form.whatsappOptIn} onChange={set('whatsappOptIn')}/>Autorizó WhatsApp</label>
        <label>Cargo<input value={form.jobTitle} maxLength={200} onChange={set('jobTitle')}/></label>
        <label>Área<Select value={form.department} onChange={set('department')} labels={departmentLabels} empty="Sin definir"/></label>
        <label>Seniority<Select value={form.seniority} onChange={set('seniority')} labels={seniorityLabels}/></label>
        <label>Rol en la decisión<Select value={form.decisionRole} onChange={set('decisionRole')} labels={decisionRoleLabels}/></label>
        <label className="full">LinkedIn<input value={form.linkedinUrl} maxLength={500} onChange={set('linkedinUrl')}/></label>
      </div></section>
      <section className="formcard"><h2>Empresa</h2><div className="fields"><CompanyPicker form={form} setForm={setForm}/>{err('companyDomain')}{err('companyId')}</div></section>
      <section className="formcard"><h2>Seguimiento</h2><div className="fields">
        <label>Responsable<select value={form.ownerId} onChange={set('ownerId')}><option value="">{isNew ? 'Asignar automáticamente' : 'Sin cambios'}</option>{options?.owners.map((item) => <option key={item.id} value={item.id}>{item.displayName}</option>)}</select></label>
        <label>Fuente<select value={form.sourceId} onChange={set('sourceId')}><option value="">Sin fuente</option>{options?.sources.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
        <label>Segmento<select value={form.segmentId} onChange={set('segmentId')}><option value="">Sin segmento</option>{options?.segments.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
        <label>Evento<select value={form.eventId} onChange={set('eventId')}><option value="">Sin evento</option>{options?.events.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
        {needsNextStep && <><label>Próximo paso<input type="datetime-local" required value={toLocalInput(form.nextStepAt)} onChange={(event) => set('nextStepAt')(fromLocalInput(event.target.value))}/>{err('nextStepAt')}</label>
          <label>Qué hay que hacer<input value={form.nextStepNote} maxLength={500} onChange={set('nextStepNote')}/></label></>}
        <label>Consentimiento<Select value={form.consentStatus} onChange={set('consentStatus')} labels={consentStatusLabels}/>{form.consentStatus === 'legitimate_interest' && <small className="leadWarning">{legitimateInterestWarning}</small>}{err('consentStatus')}</label>
        <label className="checkFilter"><input type="checkbox" checked={!!form.marketingConsent} onChange={set('marketingConsent')}/>Aceptó recibir información comercial</label>
        <label className="full">Etiquetas (separadas por coma)<input value={(form.tags ?? []).join(', ')} onChange={(event) => set('tags')(event.target.value.split(',').map((item) => item.trim()).filter(Boolean))}/>{err('tags')}</label>
        <label className="full">Notas<textarea rows={4} value={form.notes} onChange={set('notes')}/></label>
      </div></section>
    </form>
  </div></Layout>;
}

// Empresas

function CompaniesPage() {
  const navigate = useNavigate(); const [search, setSearch] = useState(''); const [industry, setIndustry] = useState(''); const [page, setPage] = useState(1); const [result, setResult] = useState(null); const [loading, setLoading] = useState(true); const [error, setError] = useState('');
  useEffect(() => { let active = true; const timer = setTimeout(() => { setLoading(true); leadsRepository.getCompanies({ search: search || undefined, industry: industry || undefined, page, pageSize: 25 }).then((value) => { if (active) { setResult(value); setError(''); } }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); }); }, 250); return () => { active = false; clearTimeout(timer); }; }, [search, industry, page]);
  return <Layout title="Empresas"><div className="content">
    {error && <p className="error">{error}</p>}
    <div className="tabletools"><label><Search/><input placeholder="Nombre o dominio" value={search} onChange={(event) => { setSearch(event.target.value); setPage(1); }}/></label><Select value={industry} onChange={(value) => { setIndustry(value); setPage(1); }} labels={industryLabels} empty="Todos los sectores"/></div>
    <div className="table companiesTable"><div className="tr th"><span>Empresa</span><span>Dominio</span><span>Sector</span><span>Tamaño</span><span>Ciudad</span><span>ICP</span><span>Contactos</span></div>
      {loading && !result ? <p className="tableState">Cargando empresas…</p> : !result?.items.length ? <p className="tableState">No hay empresas para estos filtros.</p> : result.items.map((item) => <button className="tr requestRow" key={item.id} onClick={() => navigate(`/empresas/${item.id}`)}><span><b>{item.name}</b></span><span>{item.domain ?? '—'}</span><span>{label(industryLabels, item.industry)}</span><span>{label(sizeRangeLabels, item.sizeRange)}</span><span>{item.city ?? '—'}</span><span>{label(icpFitLabels, item.icpFit)}</span><span>{item.contactCount}</span></button>)}
    </div>
    {result && <Pagination page={page} pages={Math.max(result.totalPages, 1)} loading={loading} onChange={setPage}/>}
  </div></Layout>;
}

function CompanyDetailPage() {
  const { id } = useParams(); const navigate = useNavigate(); const [company, setCompany] = useState(null); const [error, setError] = useState('');
  useEffect(() => { let active = true; leadsRepository.getCompany(id).then((value) => { if (active) setCompany(value); }).catch((value) => { if (active) setError(apiMessage(value)); }); return () => { active = false; }; }, [id]);
  if (!company) return <Layout title="Empresa"><div className="content">{error ? <p className="error">{error}</p> : 'Cargando empresa…'}</div></Layout>;
  return <Layout title={company.name} action={<Link className="viewToggle" to="/empresas"><ArrowLeft/>Empresas</Link>}><div className="content requestDetail">
    <div className="requestColumns"><section className="formcard"><h2>Datos</h2><dl>
      <Field title="Razón social">{company.legalName}</Field><Field title="NIT">{company.taxId}</Field><Field title="Dominio">{company.domain}</Field>
      <Field title="Sitio web">{company.website && <a href={company.website.startsWith('http') ? company.website : `https://${company.website}`} target="_blank" rel="noreferrer noopener">{company.website}</a>}</Field>
      <Field title="Sector">{label(industryLabels, company.industry)}</Field><Field title="Tamaño">{label(sizeRangeLabels, company.sizeRange)}</Field>
      <Field title="Ubicación">{[company.city, company.state, company.country].filter(Boolean).join(', ') || null}</Field><Field title="Ajuste ICP">{label(icpFitLabels, company.icpFit)}</Field>
      {!!company.technologies.length && <Field title="Tecnologías">{company.technologies.join(', ')}</Field>}
    </dl>{company.notes && <p className="leadNotes">{company.notes}</p>}</section>
    <section className="formcard"><h2>Contactos ({company.contacts.length})</h2>{!company.contacts.length ? <p className="muted">Sin contactos.</p> : company.contacts.map((item) => <button className="historyRow requestRow" key={item.id} onClick={() => navigate(`/leads/${item.id}`)}><b>{item.displayName}</b><span><StatusBadge status={item.lifecycleStatus}/></span><small>{item.jobTitle ?? item.email ?? ''} · {item.leadScore} pts</small></button>)}</section></div>
  </div></Layout>;
}

// Importador (3 pasos)

function ImportPage() {
  const { options } = useLeadOptions(); const [step, setStep] = useState(1); const [file, setFile] = useState(null);
  const [settings, setSettings] = useState({ profile: '', sourceId: '', segmentId: '', eventId: '', consentStatus: 'unknown' });
  const [preview, setPreview] = useState(null); const [mapping, setMapping] = useState({}); const [result, setResult] = useState(null); const [history, setHistory] = useState([]);
  const [busy, setBusy] = useState(false); const [error, setError] = useState('');
  useEffect(() => { let active = true; leadsRepository.getImports().then((value) => { if (active) setHistory(value); }).catch(() => {}); return () => { active = false; }; }, [result]);
  const set = (key) => (value) => setSettings((current) => ({ ...current, [key]: value }));
  const hunterSource = options?.sources.find((item) => item.type === 'hunter');
  const sourceId = settings.sourceId || hunterSource?.id || '';
  const runPreview = async (customMapping) => {
    if (!file) { setError('Elige un archivo CSV.'); return; }
    setBusy(true); setError('');
    try { const value = await leadsRepository.previewImport(file, { profile: settings.profile || undefined, mapping: customMapping }); setPreview(value); setMapping(value.mapping); setStep(2); }
    catch (value) { setError(apiMessage(value)); } finally { setBusy(false); }
  };
  const confirmImport = async () => {
    setBusy(true); setError('');
    try { setResult(await leadsRepository.confirmImport(file, { profile: preview.profile, mapping, sourceId: sourceId || undefined, segmentId: settings.segmentId || undefined, eventId: settings.eventId || undefined, consentStatus: settings.consentStatus })); setStep(3); }
    catch (value) { setError(value instanceof AdminApiError && value.fieldErrors ? Object.values(value.fieldErrors).flat().join(' ') : apiMessage(value)); } finally { setBusy(false); }
  };
  const restart = () => { setStep(1); setFile(null); setPreview(null); setResult(null); setError(''); };
  const mappedFields = preview ? preview.fields.filter((field) => mapping[field]) : [];
  const mappingChanged = !!preview && JSON.stringify(mapping) !== JSON.stringify(preview.mapping);
  return <Layout title="Importar leads"><div className="content editor leadImport">
    <ol className="wizardSteps">{['Archivo y opciones', 'Mapeo y previsualización', 'Resultado'].map((name, index) => <li key={name} className={step === index + 1 ? 'active' : step > index + 1 ? 'done' : ''}>{index + 1}. {name}</li>)}</ol>
    {error && <p className="error">{error}</p>}
    {step === 1 && <section className="formcard"><h2>Archivo</h2><div className="fields">
      <label className="full uploader"><Upload/><b>{file ? file.name : 'Elige el CSV exportado de Hunter o la Hoja APX'}</b><span>CSV separado por coma o punto y coma · máximo 5 MB</span><input type="file" accept=".csv,text/csv" onChange={(event) => setFile(event.target.files?.[0] ?? null)}/></label>
      <label>Formato del archivo<select value={settings.profile} onChange={(event) => set('profile')(event.target.value)}><option value="">Detectar automáticamente</option>{Object.entries(importProfileLabels).map(([value, text]) => <option key={value} value={value}>{text}</option>)}</select></label>
      <label>Fuente<select value={sourceId} onChange={(event) => set('sourceId')(event.target.value)}>{options?.sources.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
      <label>Segmento (opcional)<select value={settings.segmentId} onChange={(event) => set('segmentId')(event.target.value)}><option value="">Sin segmento</option>{options?.segments.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
      <label>Evento (opcional)<select value={settings.eventId} onChange={(event) => set('eventId')(event.target.value)}><option value="">Sin evento</option>{options?.events.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select><small className="muted">Se aplica a todas las filas. En la Hoja APX, si la fila trae "Evento relacionado" y existe, se usa ese. <Link to="/eventos">Crear evento</Link></small></label>
      <label className="full">Consentimiento de los contactos nuevos<Select value={settings.consentStatus} onChange={set('consentStatus')} labels={consentStatusLabels} values={importConsentOptions}/>
        {settings.consentStatus === 'legitimate_interest' ? <small className="leadWarning" role="alert"><AlertTriangle/>{legitimateInterestWarning}</small> : <small className="muted">Con "Desconocido", los contactos no entran a secuencias de correo hasta definir la base legal.</small>}</label>
    </div><div className="headerActions"><button className="dark" disabled={busy || !file} onClick={() => runPreview()}>{busy ? 'Leyendo…' : 'Previsualizar'}</button></div></section>}
    {step === 1 && !!history.length && <section className="formcard"><h2>Importaciones recientes</h2>{history.slice(0, 10).map((item) => <div className="historyRow" key={item.id}><b>{item.fileName}</b><span>{label(importStatusLabels, item.status)} · {dateTime(item.createdAt)}</span><small>{item.createdCount} creados · {item.updatedCount} actualizados · {item.skippedCount} omitidos · {item.errorCount} errores{item.createdByName ? ` · ${item.createdByName}` : ''} · <a href={leadsRepository.errorsCsvUrl(item.id)}>CSV de errores</a></small></div>)}</section>}
    {step === 2 && preview && <>
      <section className="formcard"><h2>{preview.fileName}</h2><p>Formato: <b>{label(importProfileLabels, preview.profile)}</b> · {preview.totalRows} filas{preview.ignoredRows ? ` (se ignora${preview.ignoredRows === 1 ? '' : 'n'} ${preview.ignoredRows} de ejemplo)` : ''} · separador "{preview.delimiter}"</p>
        {preview.warnings.map((item) => <p className="leadWarning" key={item}><AlertTriangle/>{item}</p>)}
        {settings.consentStatus === 'legitimate_interest' && <p className="leadWarning"><AlertTriangle/>{legitimateInterestWarning}</p>}
      </section>
      <section className="formcard"><h2>Mapeo de columnas</h2><p className="muted">Revisa a qué campo del CRM va cada columna del archivo. Lo que quede en "No importar" se ignora.</p><div className="mappingGrid">{preview.fields.map((field) => <label key={field}>{label(importFieldLabels, field)}<select value={mapping[field] ?? ''} onChange={(event) => setMapping((current) => ({ ...current, [field]: event.target.value || null }))}><option value="">No importar</option>{preview.headers.filter(Boolean).map((header) => <option key={header} value={header}>{header}</option>)}</select></label>)}</div>
        {!!preview.unmappedHeaders.length && <p className="muted">Columnas sin usar: {preview.unmappedHeaders.join(', ')}</p>}
        {mappingChanged && <button onClick={() => runPreview(mapping)} disabled={busy}>Aplicar mapeo y volver a previsualizar</button>}
      </section>
      <section className="formcard"><h2>Primeras {preview.rows.length} filas</h2><div className="table previewTable"><table><thead><tr><th>Fila</th><th>Avisos</th>{mappedFields.map((field) => <th key={field}>{label(importFieldLabels, field)}</th>)}</tr></thead><tbody>{preview.rows.map((row) => <tr key={row.row} className={row.issues.length ? 'withIssues' : ''}><td>{row.row}</td><td className="issuesCell">{row.issues.join(' ') || '—'}</td>{mappedFields.map((field) => <td key={field}>{row.values[field] ?? ''}</td>)}</tr>)}</tbody></table></div></section>
      <div className="headerActions"><button onClick={restart}>Volver</button><button className="dark" disabled={busy || mappingChanged || !mapping.email} title={mappingChanged ? 'Aplica el mapeo antes de importar' : !mapping.email ? 'Elige la columna del correo' : ''} onClick={confirmImport}>{busy ? 'Importando…' : `Importar ${preview.totalRows} filas`}</button></div>
    </>}
    {step === 3 && result && <section className="formcard"><h2>Resultado · {result.fileName}</h2>
      <div className="stats importStats">{[['Creados', result.createdCount], ['Actualizados', result.updatedCount], ['Omitidos', result.skippedCount], ['Errores', result.errorCount]].map(([name, value]) => <article key={name}><small>{name}</small><b>{value}</b></article>)}</div>
      {result.status === 'failed' && <p className="error">La importación se detuvo antes de terminar. Revisa el detalle.</p>}
      {!!result.issues.length && <><div className="headerActions"><a className="dark" href={leadsRepository.errorsCsvUrl(result.id)}><Download/>Descargar CSV de errores</a></div><div className="table issuesTable"><div className="tr th"><span>Fila</span><span>Correo</span><span>Resultado</span><span>Motivo</span></div>{result.issues.map((item, index) => <div className="tr" key={`${item.row}-${index}`}><span>{item.row || '—'}</span><span>{item.email ?? '—'}</span><span><em className={`leadBadge issue-${item.result}`}>{label(importResultLabels, item.result)}</em></span><span>{item.reason}</span></div>)}</div></>}
      <div className="headerActions"><button onClick={restart}>Nueva importación</button><Link className="dark" to="/leads">Ver leads</Link></div>
    </section>}
  </div></Layout>;
}

// Mis pendientes

function MyPendingPage() {
  const navigate = useNavigate(); const [result, setResult] = useState(null); const [loading, setLoading] = useState(true); const [error, setError] = useState(''); const [refresh, setRefresh] = useState(0);
  const quick = useQuickActions(() => setRefresh((value) => value + 1));
  useEffect(() => { let active = true; Promise.resolve().then(() => { if (active) setLoading(true); return leadsRepository.getPending(true); }).then((value) => { if (active) { setResult(value); setError(''); } }).catch((value) => { if (active) setError(apiMessage(value)); }).finally(() => { if (active) setLoading(false); }); return () => { active = false; }; }, [refresh]);
  const [loadingMore, setLoadingMore] = useState(false);
  // Se ordena del más vencido al más próximo: los de hoy quedan al final, así que hay que poder traer las páginas siguientes.
  const loadMore = async () => {
    setLoadingMore(true);
    try { const next = await leadsRepository.getPending(true, result.page + 1); setResult((current) => ({ ...next, items: [...current.items, ...next.items.filter((item) => !current.items.some((existing) => existing.id === item.id))] })); }
    catch (value) { setError(apiMessage(value)); } finally { setLoadingMore(false); }
  };
  const groups = useMemo(() => { const items = result?.items ?? []; return [['Vencidos', items.filter((item) => item.isOverdue)], ['Para hoy', items.filter((item) => !item.isOverdue)]]; }, [result]);
  return <Layout title="Mis pendientes" action={<div className="headerActions"><button onClick={() => setRefresh((value) => value + 1)}>Actualizar</button></div>}><div className="content">
    {error && <p className="error">{error}</p>}
    {loading && !result ? <p className="tableState">Cargando pendientes…</p> : !result?.items.length ? <section className="formcard"><h2>Todo al día</h2><p className="muted">No tienes próximos pasos vencidos ni para hoy.</p></section>
      : groups.filter(([, items]) => items.length).map(([title, items]) => <section className="formcard pendingGroup" key={title}><h2>{title} ({items.length})</h2>{items.map((item) => <div className="pendingRow" key={item.id}>
        <button className="requestRow" onClick={() => navigate(`/leads/${item.id}`)}><b>{item.displayName}</b><small>{item.companyName ?? item.email ?? ''}</small></button>
        <span><StatusBadge status={item.lifecycleStatus}/></span>
        <span className={item.isOverdue ? 'overdue' : ''}>{dateTime(item.nextStepAt)}<small className="muted">{item.nextStepNote ?? ''}</small></span>
        <QuickActions contact={item} open={quick.open}/>
      </div>)}</section>)}
    {result && result.totalItems > result.items.length && <div className="pagination"><span className="muted">Mostrando {result.items.length} de {result.totalItems}.</span><button disabled={loadingMore} onClick={loadMore}>{loadingMore ? 'Cargando…' : 'Cargar más'}</button></div>}
    {quick.dialog}
  </div></Layout>;
}

/** Rutas del módulo (se montan dentro de la ruta protegida de App). */
export function LeadsRoutes() {
  return <>
    <Route path="/leads" element={<LeadsGuard><LeadsList/></LeadsGuard>}/>
    <Route path="/leads/tablero" element={<LeadsGuard><LeadsBoard/></LeadsGuard>}/>
    <Route path="/leads/nuevo" element={<LeadsGuard write><ContactFormPage/></LeadsGuard>}/>
    <Route path="/leads/importar" element={<LeadsGuard write><ImportPage/></LeadsGuard>}/>
    <Route path="/leads/:id" element={<LeadsGuard><ContactDetailPage/></LeadsGuard>}/>
    <Route path="/leads/:id/editar" element={<LeadsGuard write><ContactFormPage/></LeadsGuard>}/>
    <Route path="/empresas" element={<LeadsGuard><CompaniesPage/></LeadsGuard>}/>
    <Route path="/empresas/:id" element={<LeadsGuard><CompanyDetailPage/></LeadsGuard>}/>
    <Route path="/pendientes" element={<LeadsGuard><MyPendingPage/></LeadsGuard>}/>
  </>;
}
