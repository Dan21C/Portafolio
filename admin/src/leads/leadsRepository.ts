import { apiRequest } from '../api/apiClient';

const BASE = '/api/v1/admin/leads';

export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalItems: number; totalPages: number; }
export interface LeadReference { id: string; name: string; }
export interface LeadOwner { id: string; displayName: string; roles: string[]; }
export interface LeadSource { id: string; type: string; name: string; detail?: string | null; campaign?: string | null; }
export interface LeadOptions { enums: Record<string, string[]>; sources: LeadSource[]; owners: LeadOwner[]; segments: LeadReference[]; events: LeadReference[]; }

export interface ContactListItem {
  id: string; displayName: string; email?: string | null; phone?: string | null; jobTitle?: string | null; companyId?: string | null; companyName?: string | null;
  lifecycleStatus: string; emailStatus: string; needsReview: boolean; leadScore: number; ownerId?: string | null; ownerName?: string | null;
  sourceId?: string | null; sourceName?: string | null; attemptsCount: number; lastContactAt?: string | null; nextStepAt?: string | null; nextStepNote?: string | null;
  isOverdue: boolean; createdAt: string; rowVersion: string;
}
export interface Interaction {
  id: string; channel: string; direction: string; outcome: string; subject?: string | null; content?: string | null; occurredAt: string; userName?: string | null; createdByType: string; createdByAgent?: string | null;
  campaign?: string | null; eventId?: string | null; eventName?: string | null; sender?: string | null; inReplyToId?: string | null;
}
export interface StatusHistory { id: string; fromStatus?: string | null; toStatus: string; reason?: string | null; changedByType: string; changedByUserName?: string | null; changedByAgent?: string | null; changedAt: string; }
export interface OpportunitySummary { id: string; title: string; stage: string; serviceType?: string | null; estimatedValue?: number | null; currency: string; expectedCloseDate?: string | null; createdAt: string; }
export interface CompanySummary { id: string; name: string; domain?: string | null; industry?: string | null; sizeRange?: string | null; icpFit: string; }
export interface ContactDetail {
  id: string; displayName: string; firstName?: string | null; lastName?: string | null; jobTitle?: string | null; department?: string | null; seniority: string; decisionRole: string;
  email?: string | null; emailStatus: string; hunterConfidence?: number | null; phone?: string | null; hasWhatsapp: boolean; whatsappOptIn: boolean; linkedinUrl?: string | null;
  company?: CompanySummary | null; lifecycleStatus: string; discardReason?: string | null; consentStatus: string; consentAt?: string | null; consentSource?: string | null;
  marketingConsent: boolean; marketingConsentAt?: string | null; sourceId?: string | null; sourceName?: string | null; segmentId?: string | null; eventId?: string | null; eventName?: string | null;
  ownerId?: string | null; ownerName?: string | null; utmSource?: string | null; utmMedium?: string | null; utmCampaign?: string | null; utmContent?: string | null; utmTerm?: string | null;
  leadScore: number; needsReview: boolean; isBlocked: boolean; attemptsCount: number; firstContactAt?: string | null; lastContactAt?: string | null; lastReplyAt?: string | null;
  nextStepAt?: string | null; nextStepNote?: string | null; isOverdue: boolean; sequenceId?: string | null; sequenceStep?: number | null; tags: string[]; notes?: string | null;
  allowedTransitions: string[]; createdAt: string; updatedAt: string; interactions: Interaction[]; statusHistory: StatusHistory[]; opportunities: OpportunitySummary[]; rowVersion: string;
}
/** Campos editables del contacto (ContactInput del backend). */
export interface ContactInput {
  firstName?: string | null; lastName?: string | null; jobTitle?: string | null; department?: string | null; seniority?: string | null; decisionRole?: string | null;
  email?: string | null; emailStatus?: string | null; hunterConfidence?: number | null; phone?: string | null; hasWhatsapp: boolean; whatsappOptIn: boolean; linkedinUrl?: string | null;
  companyId?: string | null; companyName?: string | null; companyDomain?: string | null; consentStatus?: string | null; consentSource?: string | null;
  sourceId?: string | null; segmentId?: string | null; eventId?: string | null; ownerId?: string | null;
  utmSource?: string | null; utmMedium?: string | null; utmCampaign?: string | null; utmContent?: string | null; utmTerm?: string | null;
  nextStepAt?: string | null; nextStepNote?: string | null; tags?: string[]; notes?: string | null; marketingConsent?: boolean | null;
}
export interface ContactQuery { status?: string; ownerId?: string; segmentId?: string; eventId?: string; sourceId?: string; companyId?: string; needsReview?: boolean; overdue?: boolean; search?: string; sort?: string; page?: number; pageSize?: number; }
export interface InteractionInput {
  channel: string; direction: string; outcome: string; subject?: string | null; content?: string | null; occurredAt?: string | null; nextStepAt?: string | null; nextStepNote?: string | null;
  campaign?: string | null; eventId?: string | null; sender?: string | null; allowDuplicate?: boolean;
}
export interface InteractionResult { interaction: Interaction; created: boolean; opportunityId?: string | null; contact: ContactDetail; }
export interface SentEmailInput { subject: string; campaign?: string | null; eventId?: string | null; sentAt?: string | null; sender?: string | null; notes?: string | null; allowDuplicate?: boolean; }
export interface BulkEmailItem { contactId: string; result: 'created' | 'skipped' | 'error'; code?: string | null; reason?: string | null; interactionId?: string | null; }
export interface BulkEmailResult { created: number; skipped: number; errors: number; items: BulkEmailItem[]; }
export interface ReplyInput { outcome: string; repliedAt?: string | null; content?: string | null; nextStepAt?: string | null; nextStepNote?: string | null; }

export interface VenueInput { name: string; city?: string | null; country?: string | null; address?: string | null; capacity?: number | null; website?: string | null; notes?: string | null; }
export interface Venue extends VenueInput { id: string; eventCount: number; createdAt: string; updatedAt: string; rowVersion: string; }
export interface VenueQuery { search?: string; page?: number; pageSize?: number; }
export interface EventInput {
  name: string; edition?: number | null; venueId?: string | null; city?: string | null; country?: string | null; startDate?: string | null; endDate?: string | null;
  sectors?: string[]; estimatedAttendees?: number | null; impact?: string | null; website?: string | null; status?: string | null; notes?: string | null;
}
export interface EventListItem { id: string; name: string; edition?: number | null; displayName: string; venueId?: string | null; venueName?: string | null; city?: string | null; startDate?: string | null; endDate?: string | null; sectors: string[]; impact?: string | null; status: string; contactCount: number; rowVersion: string; }
export interface EventSummary { contacts: number; contacted: number; replied: number; opportunities: number; }
export interface EventDetail extends Omit<EventListItem, 'contactCount'> { country?: string | null; estimatedAttendees?: number | null; website?: string | null; notes?: string | null; summary: EventSummary; createdAt: string; updatedAt: string; }
export interface EventQuery { search?: string; status?: string; city?: string; from?: string; to?: string; page?: number; pageSize?: number; }

export interface CompanyListItem { id: string; name: string; domain?: string | null; industry?: string | null; sizeRange?: string | null; city?: string | null; icpFit: string; contactCount: number; createdAt: string; }
export interface CompanyContact { id: string; displayName: string; email?: string | null; jobTitle?: string | null; lifecycleStatus: string; leadScore: number; }
export interface CompanyDetail extends Omit<CompanyListItem, 'contactCount'> { legalName?: string | null; taxId?: string | null; country?: string | null; state?: string | null; website?: string | null; linkedinUrl?: string | null; technologies: string[]; notes?: string | null; updatedAt: string; contacts: CompanyContact[]; rowVersion: string; }
export interface CompanyQuery { search?: string; industry?: string; icpFit?: string; sort?: string; page?: number; pageSize?: number; }

export interface ImportPreviewRow { row: number; values: Record<string, string | null>; issues: string[]; }
export interface ImportPreview { fileName: string; profile: string; ignoredRows: number; totalRows: number; delimiter: string; headers: string[]; mapping: Record<string, string | null>; unmappedHeaders: string[]; fields: string[]; rows: ImportPreviewRow[]; warnings: string[]; maxRows: number; }
export interface ImportIssue { row: number; email?: string | null; result: string; reason: string; }
export interface ImportBatch { id: string; fileName: string; status: string; sourceId: string; sourceName?: string | null; segmentId?: string | null; eventId?: string | null; createdByName?: string | null; totalRows: number; createdCount: number; updatedCount: number; skippedCount: number; errorCount: number; issues: ImportIssue[]; createdAt: string; }
export interface ImportOptions { profile?: string; mapping?: Record<string, string | null>; sourceId?: string; segmentId?: string; eventId?: string; consentStatus?: string; }

const query = (values: object) => {
  const p = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== null && value !== '') p.set(key, String(value));
  return p.toString();
};

/** Arma el ContactInput completo desde el detalle: el PUT reemplaza todos los campos editables. */
export const toContactInput = (c: ContactDetail): ContactInput => ({
  firstName: c.firstName, lastName: c.lastName, jobTitle: c.jobTitle, department: c.department, seniority: c.seniority, decisionRole: c.decisionRole,
  email: c.email, emailStatus: c.emailStatus, hunterConfidence: c.hunterConfidence, phone: c.phone, hasWhatsapp: c.hasWhatsapp, whatsappOptIn: c.whatsappOptIn, linkedinUrl: c.linkedinUrl,
  companyId: c.company?.id ?? null, companyName: null, companyDomain: null, consentStatus: c.consentStatus, consentSource: c.consentSource,
  sourceId: c.sourceId, segmentId: c.segmentId, eventId: c.eventId, ownerId: c.ownerId,
  utmSource: c.utmSource, utmMedium: c.utmMedium, utmCampaign: c.utmCampaign, utmContent: c.utmContent, utmTerm: c.utmTerm,
  nextStepAt: c.nextStepAt, nextStepNote: c.nextStepNote, tags: c.tags, notes: c.notes, marketingConsent: c.marketingConsent,
});

const importForm = (file: File, options: ImportOptions) => {
  const form = new FormData();
  form.append('file', file);
  if (options.profile) form.append('profile', options.profile);
  if (options.mapping) form.append('mapping', JSON.stringify(options.mapping));
  for (const key of ['sourceId', 'segmentId', 'eventId', 'consentStatus'] as const) if (options[key]) form.append(key, options[key]!);
  return form;
};

export class ApiLeadsRepository {
  getOptions(): Promise<LeadOptions> { return apiRequest(`${BASE}/options`); }

  getContacts(q: ContactQuery = {}): Promise<PagedResult<ContactListItem>> { return apiRequest(`${BASE}/contacts?${query({ sort: 'newest', page: 1, pageSize: 20, ...q })}`); }
  getPending(includeToday = true, page = 1): Promise<PagedResult<ContactListItem>> { return apiRequest(`${BASE}/contacts/overdue?${query({ mine: true, today: includeToday, page, pageSize: 50 })}`); }
  getContact(id: string): Promise<ContactDetail> { return apiRequest(`${BASE}/contacts/${id}`); }
  createContact(input: ContactInput): Promise<ContactDetail> { return apiRequest(`${BASE}/contacts`, { method: 'POST', body: JSON.stringify(input) }); }
  updateContact(id: string, input: ContactInput, rowVersion: string): Promise<ContactDetail> { return apiRequest(`${BASE}/contacts/${id}`, { method: 'PUT', body: JSON.stringify({ contact: input, rowVersion }) }); }
  deleteContact(id: string, rowVersion: string): Promise<void> { return apiRequest(`${BASE}/contacts/${id}?${query({ rowVersion })}`, { method: 'DELETE' }); }
  changeStatus(id: string, status: string, rowVersion: string, reason?: string, nextStepAt?: string | null, nextStepNote?: string | null): Promise<ContactDetail> {
    return apiRequest(`${BASE}/contacts/${id}/status`, { method: 'POST', body: JSON.stringify({ status, reason: reason || null, nextStepAt: nextStepAt || null, nextStepNote: nextStepNote || null, sequenceId: null, rowVersion }) });
  }
  reassign(id: string, ownerId: string, rowVersion: string): Promise<ContactDetail> { return apiRequest(`${BASE}/contacts/${id}/owner`, { method: 'POST', body: JSON.stringify({ ownerId, rowVersion }) }); }
  setNextStep(id: string, nextStepAt: string | null, nextStepNote: string | null, rowVersion: string): Promise<ContactDetail> { return apiRequest(`${BASE}/contacts/${id}/next-step`, { method: 'POST', body: JSON.stringify({ nextStepAt, nextStepNote, rowVersion }) }); }
  addInteraction(id: string, input: InteractionInput): Promise<InteractionResult> { return apiRequest(`${BASE}/contacts/${id}/interactions`, { method: 'POST', body: JSON.stringify({ externalMessageId: null, opportunityId: null, ...input }) }); }
  /** Registra un correo enviado a varios contactos; devuelve el resultado de cada uno. */
  bulkEmails(contactIds: string[], email: SentEmailInput): Promise<BulkEmailResult> { return apiRequest(`${BASE}/interactions/bulk`, { method: 'POST', body: JSON.stringify({ contactIds, email }) }); }
  markReply(contactId: string, interactionId: string, input: ReplyInput): Promise<InteractionResult> { return apiRequest(`${BASE}/contacts/${contactId}/interactions/${interactionId}/reply`, { method: 'POST', body: JSON.stringify(input) }); }
  /** Contacto con exactamente ese correo (aviso de duplicado en el formulario). */
  async findByEmail(email: string, exceptId?: string): Promise<ContactListItem | null> {
    const normalized = email.trim().toLowerCase();
    if (!normalized.includes('@')) return null;
    const result = await this.getContacts({ search: normalized, pageSize: 10 });
    return result.items.find((item) => item.email?.toLowerCase() === normalized && item.id !== exceptId) ?? null;
  }

  getCompanies(q: CompanyQuery = {}): Promise<PagedResult<CompanyListItem>> { return apiRequest(`${BASE}/companies?${query({ sort: 'name', page: 1, pageSize: 20, ...q })}`); }
  getCompany(id: string): Promise<CompanyDetail> { return apiRequest(`${BASE}/companies/${id}`); }

  getVenues(q: VenueQuery = {}): Promise<PagedResult<Venue>> { return apiRequest(`${BASE}/venues?${query({ page: 1, pageSize: 20, ...q })}`); }
  createVenue(input: VenueInput): Promise<Venue> { return apiRequest(`${BASE}/venues`, { method: 'POST', body: JSON.stringify(input) }); }
  updateVenue(id: string, input: VenueInput, rowVersion: string): Promise<Venue> { return apiRequest(`${BASE}/venues/${id}`, { method: 'PUT', body: JSON.stringify({ venue: input, rowVersion }) }); }
  deleteVenue(id: string, rowVersion: string): Promise<void> { return apiRequest(`${BASE}/venues/${id}?${query({ rowVersion })}`, { method: 'DELETE' }); }

  getEvents(q: EventQuery = {}): Promise<PagedResult<EventListItem>> { return apiRequest(`${BASE}/events?${query({ page: 1, pageSize: 20, ...q })}`); }
  getEvent(id: string): Promise<EventDetail> { return apiRequest(`${BASE}/events/${id}`); }
  createEvent(input: EventInput): Promise<EventDetail> { return apiRequest(`${BASE}/events`, { method: 'POST', body: JSON.stringify(input) }); }
  updateEvent(id: string, input: EventInput, rowVersion: string): Promise<EventDetail> { return apiRequest(`${BASE}/events/${id}`, { method: 'PUT', body: JSON.stringify({ event: input, rowVersion }) }); }
  deleteEvent(id: string, rowVersion: string): Promise<void> { return apiRequest(`${BASE}/events/${id}?${query({ rowVersion })}`, { method: 'DELETE' }); }

  previewImport(file: File, options: ImportOptions = {}): Promise<ImportPreview> { return apiRequest(`${BASE}/imports/hunter/preview`, { method: 'POST', body: importForm(file, options) }); }
  confirmImport(file: File, options: ImportOptions): Promise<ImportBatch> { return apiRequest(`${BASE}/imports/hunter/confirm`, { method: 'POST', body: importForm(file, options) }); }
  getImport(id: string): Promise<ImportBatch> { return apiRequest(`${BASE}/imports/${id}`); }
  getImports(): Promise<ImportBatch[]> { return apiRequest(`${BASE}/imports`); }
  /** URL del CSV de errores (la sesión va en la cookie, así que basta con abrir el enlace). */
  errorsCsvUrl(id: string): string { return `${(import.meta.env.VITE_API_URL as string | undefined)?.replace(/\/$/, '') ?? ''}${BASE}/imports/${id}/errors.csv`; }
}

export const leadsRepository = new ApiLeadsRepository();
