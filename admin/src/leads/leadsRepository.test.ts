import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AdminApiError } from '../api/apiClient';
import { ApiLeadsRepository, toContactInput, type ContactDetail } from './leadsRepository';
import { fromLocalInput, toLocalInput } from './leadDates';
import { eventStatusLabels, importConsentOptions, label, lifecycleStatusLabels, lifecycleStatusOrder, outcomeLabels, replyOutcomes } from './leadLabels';

const json = (body: unknown, status = 200) => new Response(status === 204 ? null : JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
const page = (items: unknown[] = []) => ({ items, page: 1, pageSize: 20, totalItems: items.length, totalPages: 1 });
const body = (call: unknown[] | undefined) => JSON.parse(((call?.[1] as RequestInit | undefined)?.body as string) ?? 'null');

describe('leads API repository', () => {
  const fetchMock = vi.fn<typeof fetch>();
  const repo = new ApiLeadsRepository();
  beforeEach(() => { fetchMock.mockReset(); vi.stubGlobal('fetch', fetchMock); });
  afterEach(() => { vi.unstubAllGlobals(); });

  it('sends only the filters that have a value', async () => {
    fetchMock.mockResolvedValue(json(page()));
    await repo.getContacts({ status: 'new', ownerId: '', needsReview: true, overdue: undefined, search: 'ana', page: 2 });
    const url = String(fetchMock.mock.calls[0]?.[0]);
    expect(url).toContain('/api/v1/admin/leads/contacts?');
    expect(url).toContain('status=new'); expect(url).toContain('needsReview=true'); expect(url).toContain('search=ana'); expect(url).toContain('page=2');
    expect(url).not.toContain('ownerId'); expect(url).not.toContain('overdue');
  });

  it('asks for my pending contacts including today', async () => {
    fetchMock.mockResolvedValue(json(page()));
    await repo.getPending();
    expect(String(fetchMock.mock.calls[0]?.[0])).toMatch(/contacts\/overdue\?mine=true&today=true/);
  });

  it('changes status, reassigns and sets the next step with the row version', async () => {
    fetchMock.mockImplementation(async () => json({ id: 'c' }));
    await repo.changeStatus('c', 'discarded', '7', 'Sin presupuesto');
    expect(fetchMock.mock.calls[0]?.[0]).toContain('/contacts/c/status');
    expect(body(fetchMock.mock.calls[0])).toEqual({ status: 'discarded', reason: 'Sin presupuesto', nextStepAt: null, nextStepNote: null, sequenceId: null, rowVersion: '7' });
    await repo.reassign('c', 'owner-1', '8');
    expect(body(fetchMock.mock.calls[1])).toEqual({ ownerId: 'owner-1', rowVersion: '8' });
    await repo.setNextStep('c', '2026-12-10T14:00:00.000Z', 'Llamar', '9');
    expect(fetchMock.mock.calls[2]?.[0]).toContain('/contacts/c/next-step');
    expect(body(fetchMock.mock.calls[2])).toEqual({ nextStepAt: '2026-12-10T14:00:00.000Z', nextStepNote: 'Llamar', rowVersion: '9' });
  });

  it('surfaces the backend message when a transition is not valid', async () => {
    fetchMock.mockResolvedValue(json({ code: 'invalid_transition', detail: 'No se puede pasar de nuevo a cliente.' }, 400));
    await expect(repo.changeStatus('c', 'customer', '1')).rejects.toMatchObject<Partial<AdminApiError>>({ status: 400, code: 'invalid_transition', detail: 'No se puede pasar de nuevo a cliente.' });
  });

  it('finds duplicates by exact email only and ignores the contact being edited', async () => {
    fetchMock.mockImplementation(async () => json(page([{ id: 'a', email: 'ana@acme.co' }, { id: 'b', email: 'ana@acme.com' }])));
    await expect(repo.findByEmail(' ANA@acme.co ')).resolves.toMatchObject({ id: 'a' });
    await expect(repo.findByEmail('ana@acme.co', 'a')).resolves.toBeNull();
    await expect(repo.findByEmail('sin-arroba')).resolves.toBeNull();
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it('uploads the CSV as multipart with profile, mapping and import options', async () => {
    fetchMock.mockResolvedValue(json({ id: 'batch' }, 201));
    const file = new File(['Correo\na@b.co\n'], 'hoja.csv', { type: 'text/csv' });
    await repo.confirmImport(file, { profile: 'apx_sheet', mapping: { email: 'Correo', phone: null }, sourceId: 's', consentStatus: 'legitimate_interest' });
    expect(fetchMock.mock.calls[0]?.[0]).toContain('/imports/hunter/confirm');
    const form = (fetchMock.mock.calls[0]?.[1] as RequestInit).body as FormData;
    expect(form).toBeInstanceOf(FormData);
    expect(form.get('file')).toBeInstanceOf(File);
    expect(form.get('profile')).toBe('apx_sheet');
    expect(JSON.parse(form.get('mapping') as string)).toEqual({ email: 'Correo', phone: null });
    expect(form.get('sourceId')).toBe('s'); expect(form.get('consentStatus')).toBe('legitimate_interest');
    expect(form.has('segmentId')).toBe(false);
  });

  it('sends the bulk sent-email and the reply to their endpoints', async () => {
    fetchMock.mockImplementation(async () => json({ created: 1, skipped: 0, errors: 0, items: [] }));
    await repo.bulkEmails(['a', 'b'], { subject: 'Propuesta', campaign: 'ANATO 1', eventId: null, allowDuplicate: false });
    expect(fetchMock.mock.calls[0]?.[0]).toContain('/api/v1/admin/leads/interactions/bulk');
    expect(body(fetchMock.mock.calls[0])).toEqual({ contactIds: ['a', 'b'], email: { subject: 'Propuesta', campaign: 'ANATO 1', eventId: null, allowDuplicate: false } });
    await repo.markReply('c', 'i', { outcome: 'replied_positive', content: 'Sí' });
    expect(fetchMock.mock.calls[1]?.[0]).toContain('/contacts/c/interactions/i/reply');
    expect(body(fetchMock.mock.calls[1])).toEqual({ outcome: 'replied_positive', content: 'Sí' });
  });

  it('surfaces the 72-hour duplicate so the form can offer to register anyway', async () => {
    fetchMock.mockResolvedValue(json({ code: 'duplicate_campaign_email', detail: 'Este contacto ya tiene un correo de la campaña "X"…' }, 409));
    await expect(repo.addInteraction('c', { channel: 'email', direction: 'outbound', outcome: 'sent', campaign: 'X' })).rejects.toMatchObject<Partial<AdminApiError>>({ status: 409, code: 'duplicate_campaign_email' });
  });

  it('filters events by status, city and date range and wraps updates with the row version', async () => {
    fetchMock.mockImplementation(async () => json(page()));
    await repo.getEvents({ status: 'in_campaign', city: 'Bogotá', from: '2027-01-01', to: '', search: '' });
    const url = String(fetchMock.mock.calls[0]?.[0]);
    expect(url).toContain('/events?'); expect(url).toContain('status=in_campaign'); expect(url).toContain('from=2027-01-01');
    expect(url).not.toContain('to='); expect(url).not.toContain('search=');
    await repo.updateEvent('e', { name: 'ANATO', edition: 2027 }, '5');
    expect(body(fetchMock.mock.calls[1])).toEqual({ event: { name: 'ANATO', edition: 2027 }, rowVersion: '5' });
    await repo.updateVenue('v', { name: 'Corferias' }, '6');
    expect(body(fetchMock.mock.calls[2])).toEqual({ venue: { name: 'Corferias' }, rowVersion: '6' });
  });

  it('builds the full contact input from the detail so a PUT does not wipe fields', () => {
    const detail = { firstName: 'Ana', company: { id: 'co' }, segmentId: 'seg', eventId: null, tags: ['feria'], marketingConsent: true, nextStepAt: '2026-12-10T14:00:00Z', hasWhatsapp: false, whatsappOptIn: false } as unknown as ContactDetail;
    const input = toContactInput(detail);
    expect(input).toMatchObject({ firstName: 'Ana', companyId: 'co', companyName: null, segmentId: 'seg', tags: ['feria'], marketingConsent: true, nextStepAt: '2026-12-10T14:00:00Z' });
  });
});

describe('lead helpers', () => {
  it('round-trips datetime-local values through UTC', () => {
    const iso = fromLocalInput('2026-12-10T09:30');
    expect(iso).toMatch(/Z$/);
    expect(toLocalInput(iso)).toBe('2026-12-10T09:30');
    expect(fromLocalInput('')).toBeNull(); expect(toLocalInput(null)).toBe('');
  });

  it('translates every status and falls back to the raw value', () => {
    expect(lifecycleStatusOrder.every((status) => lifecycleStatusLabels[status])).toBe(true);
    expect(label(outcomeLabels, 'meeting_booked')).toBe('Reunión agendada');
    expect(label(outcomeLabels, 'nuevo_valor')).toBe('nuevo_valor');
    expect(label(outcomeLabels, null)).toBe('—');
    expect(importConsentOptions).not.toContain('opted_in');
    expect(replyOutcomes.every((outcome) => outcomeLabels[outcome])).toBe(true);
    expect(Object.keys(eventStatusLabels)).toEqual(['prospect', 'in_campaign', 'closed', 'discarded']);
  });
});
