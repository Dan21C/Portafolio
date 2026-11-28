// Medición de conversiones y consentimiento de cookies.
//
// - Google Analytics 4 (index.html) mide siempre la analítica básica. Las señales de
//   publicidad (ad_storage, ad_user_data, ad_personalization) quedan negadas hasta que la
//   persona acepte en el banner de cookies (Google Consent Mode v2).
// - Meta Pixel y LinkedIn Insight Tag solo se cargan después de aceptar, y solo si su ID
//   está configurado en las variables de entorno:
//     VITE_META_PIXEL_ID, VITE_LINKEDIN_PARTNER_ID, VITE_LINKEDIN_LEAD_CONVERSION_ID
// - Nunca se envían datos personales (nombre, correo, teléfono) a estas plataformas.

const CONSENT_KEY = 'apx-cookie-consent';
const META_PIXEL_ID = import.meta.env.VITE_META_PIXEL_ID || '';
const LINKEDIN_PARTNER_ID = import.meta.env.VITE_LINKEDIN_PARTNER_ID || '';
const LINKEDIN_LEAD_CONVERSION_ID = import.meta.env.VITE_LINKEDIN_LEAD_CONVERSION_ID || '';

const isBrowser = typeof window !== 'undefined';
let marketingLoaded = false;

/** 'granted', 'denied' o null si la persona aún no ha elegido. */
export function readConsent() {
  if (!isBrowser) return null;
  try {
    const value = localStorage.getItem(CONSENT_KEY);
    return value === 'granted' || value === 'denied' ? value : null;
  } catch {
    return null;
  }
}

export function saveConsent(value) {
  if (!isBrowser) return;
  try {
    localStorage.setItem(CONSENT_KEY, value);
  } catch {
    // Sin almacenamiento (modo privado estricto): la elección vale solo para esta visita.
  }
  applyConsent(value);
}

/** Aplica la elección: actualiza Consent Mode y, si se aceptó, carga los píxeles. */
export function applyConsent(value) {
  if (!isBrowser) return;
  const granted = value === 'granted' ? 'granted' : 'denied';
  window.gtag?.('consent', 'update', { ad_storage: granted, ad_user_data: granted, ad_personalization: granted });
  if (granted === 'granted') loadMarketingTags();
}

export const hasMarketingTags = () => Boolean(META_PIXEL_ID || LINKEDIN_PARTNER_ID);

function loadScript(src) {
  const script = document.createElement('script');
  script.async = true;
  script.src = src;
  document.head.appendChild(script);
}

function loadMarketingTags() {
  if (marketingLoaded) return;
  marketingLoaded = true;

  if (META_PIXEL_ID && !window.fbq) {
    const fbq = function fbq(...args) {
      if (fbq.callMethod) fbq.callMethod(...args);
      else fbq.queue.push(args);
    };
    fbq.push = fbq; fbq.loaded = true; fbq.version = '2.0'; fbq.queue = [];
    window.fbq = fbq; window._fbq = fbq;
    loadScript('https://connect.facebook.net/en_US/fbevents.js');
    window.fbq('init', META_PIXEL_ID);
    window.fbq('track', 'PageView');
  }

  if (LINKEDIN_PARTNER_ID && !window.lintrk) {
    window._linkedin_partner_id = LINKEDIN_PARTNER_ID;
    window._linkedin_data_partner_ids = window._linkedin_data_partner_ids || [];
    window._linkedin_data_partner_ids.push(LINKEDIN_PARTNER_ID);
    const lintrk = function lintrk(action, data) { lintrk.q.push([action, data]); };
    lintrk.q = [];
    window.lintrk = lintrk;
    loadScript('https://snap.licdn.com/li.lms-analytics/insight.min.js');
  }
}

/** Vista de página en navegación interna (GA4 ya las mide con su medición mejorada). */
export function trackPageView() {
  if (!isBrowser) return;
  window.fbq?.('track', 'PageView');
}

/**
 * Lead enviado con éxito. `source`: 'contact_form' | 'proposal_form'.
 * `details` solo lleva datos no personales (tipo de proyecto, número de soluciones…).
 */
export function trackLead(source, details = {}) {
  if (!isBrowser) return;
  window.gtag?.('event', 'generate_lead', { lead_source: source, ...details });
  window.fbq?.('track', 'Lead', { content_name: source });
  if (LINKEDIN_LEAD_CONVERSION_ID) window.lintrk?.('track', { conversion_id: Number(LINKEDIN_LEAD_CONVERSION_ID) });
}

/** Clic en un canal de contacto directo (WhatsApp, correo). */
export function trackContact(method, placement) {
  if (!isBrowser) return;
  window.gtag?.('event', 'contact', { method, placement });
  window.fbq?.('track', 'Contact', { content_name: method });
}
