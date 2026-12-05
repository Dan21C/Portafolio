// Único lugar donde se traducen los valores (snake_case) que manda la API de leads.

export const lifecycleStatusLabels: Record<string, string> = {
  new: 'Nuevo', in_sequence: 'En secuencia', contacted: 'Contactado', replied: 'Respondió', qualified: 'Calificado',
  opportunity: 'Oportunidad', customer: 'Cliente', unresponsive: 'Sin respuesta', discarded: 'Descartado', do_not_contact: 'No contactar',
};
/** Orden de las columnas del tablero. */
export const lifecycleStatusOrder = ['new', 'in_sequence', 'contacted', 'replied', 'qualified', 'opportunity', 'customer', 'unresponsive', 'discarded', 'do_not_contact'];

export const emailStatusLabels: Record<string, string> = { valid: 'Válido', accept_all: 'Acepta todo', unknown: 'Desconocido', invalid: 'Inválido', not_verified: 'Sin verificar' };
export const consentStatusLabels: Record<string, string> = { unknown: 'Desconocido', legitimate_interest: 'Interés legítimo', opted_in: 'Autorizado', opted_out: 'Retiró consentimiento' };
export const departmentLabels: Record<string, string> = { marketing: 'Marketing', communications: 'Comunicaciones', executive: 'Gerencia', events: 'Eventos', purchasing: 'Compras', it: 'Tecnología', other: 'Otra' };
export const seniorityLabels: Record<string, string> = { executive: 'Directivo', director: 'Director', manager: 'Gerente', senior: 'Senior', junior: 'Junior', unknown: 'Sin definir' };
export const decisionRoleLabels: Record<string, string> = { decision_maker: 'Decisor', influencer: 'Influenciador', operational: 'Operativo', unknown: 'Sin definir' };
export const industryLabels: Record<string, string> = {
  tourism: 'Turismo', retail: 'Retail', banking_insurance: 'Banca y seguros', btl_agency: 'Agencia BTL', government_guild: 'Gobierno y gremios',
  education: 'Educación', technology: 'Tecnología', consumer_goods: 'Consumo masivo', other: 'Otro',
};
export const sizeRangeLabels: Record<string, string> = { '1_10': '1-10', '11_50': '11-50', '51_200': '51-200', '201_1000': '201-1000', '1000_plus': '1000+' };
export const icpFitLabels: Record<string, string> = { a: 'A', b: 'B', c: 'C', unknown: 'Sin evaluar' };
export const channelLabels: Record<string, string> = { email: 'Correo', call: 'Llamada', whatsapp: 'WhatsApp', linkedin: 'LinkedIn', meeting: 'Reunión', event: 'Evento', other: 'Otro' };
export const directionLabels: Record<string, string> = { outbound: 'Saliente', inbound: 'Entrante' };
export const outcomeLabels: Record<string, string> = {
  sent: 'Enviado', no_answer: 'Sin respuesta', bounced: 'Rebotó', replied_positive: 'Respondió (positivo)', replied_neutral: 'Respondió (neutral)',
  replied_negative: 'Respondió (negativo)', unsubscribe_request: 'Pidió no ser contactado', meeting_booked: 'Reunión agendada', other: 'Otro',
};
export const opportunityStageLabels: Record<string, string> = { meeting: 'Reunión', proposal_sent: 'Propuesta enviada', negotiation: 'Negociación', won: 'Ganada', lost: 'Perdida' };
export const eventStatusLabels: Record<string, string> = { prospect: 'Prospecto', in_campaign: 'En campaña', closed: 'Cerrado', discarded: 'Descartado' };
export const eventImpactLabels: Record<string, string> = { low: 'Bajo', medium: 'Medio', high: 'Alto' };
/** Resultados que se pueden marcar como respuesta a un correo. */
export const replyOutcomes = ['replied_positive', 'replied_neutral', 'replied_negative', 'meeting_booked', 'unsubscribe_request'];
export const bulkResultLabels: Record<string, string> = { created: 'Registrado', skipped: 'Omitido', error: 'Error' };
export const actorTypeLabels: Record<string, string> = { user: 'Usuario', agent: 'Agente', system: 'Sistema' };
export const importProfileLabels: Record<string, string> = { hunter: 'Hunter (export CSV)', apx_sheet: 'Hoja APX' };
export const importStatusLabels: Record<string, string> = { pending: 'Pendiente', processing: 'Procesando', completed: 'Completada', failed: 'Falló' };
export const importResultLabels: Record<string, string> = { skipped: 'Omitida', error: 'Error', warning: 'Aviso' };
export const importFieldLabels: Record<string, string> = {
  email: 'Correo', first_name: 'Nombre', last_name: 'Apellido', full_name: 'Nombre completo', job_title: 'Cargo', department: 'Área', seniority: 'Seniority',
  linkedin_url: 'LinkedIn', phone: 'Teléfono', confidence: 'Confianza', verification_status: 'Estado del correo', company_name: 'Empresa', domain: 'Dominio',
  industry: 'Sector', company_size: 'Tamaño', city: 'Ciudad', country: 'País', website: 'Sitio web', city_country: 'Ciudad / país', origin: 'Origen',
  event_name: 'Evento relacionado', lead_status: 'Estado', registered_at: 'Fecha de registro', notes: 'Notas',
};
/** Consentimientos que se pueden elegir al importar (el backend rechaza opted_in sin prueba). */
export const importConsentOptions = ['unknown', 'legitimate_interest'];
export const legitimateInterestWarning = 'Confirma que tienes base legal para contactar a estas personas; cada correo debe incluir opción de darse de baja.';

/** Estados que exigen motivo al pasar a ellos. */
export const statusesRequiringReason = new Set(['discarded']);
/** Estados activos: deben tener próximo paso (regla 7). */
export const activeStatuses = new Set(['new', 'in_sequence', 'contacted', 'replied', 'qualified']);

export const label = (labels: Record<string, string>, value?: string | null, fallback = '—') => value == null || value === '' ? fallback : labels[value] ?? value;
