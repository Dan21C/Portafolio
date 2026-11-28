// Datos de contacto, redes y de la empresa en un solo lugar.
// Cambiar un enlace aquí lo cambia en el sitio, los pies de página, la política y el JSON-LD.

export const CONTACT = {
  email: 'apxtechlab@gmail.com',
  whatsappNumber: '573107700619', // formato wa.me: país + número, sin "+" ni espacios
  phoneDisplay: '+57 310 770 0619',
};

export const whatsappUrl = (text = 'Hola APX, quiero información sobre sus experiencias interactivas.') =>
  `https://wa.me/${CONTACT.whatsappNumber}?text=${encodeURIComponent(text)}`;

// LinkedIn: cuando exista la página de empresa, poner aquí https://www.linkedin.com/company/<nombre>/
// (la ruta /in/ es de perfiles personales y no sirve para LinkedIn Ads).
export const SOCIAL = {
  linkedin: 'https://www.linkedin.com/in/apxtech',
  instagram: 'https://www.instagram.com/apxtechlab/',
  youtube: 'https://www.youtube.com/@APXTechL',
  tiktok: 'https://www.tiktok.com/@apxtechco',
};

// Responsable del tratamiento de datos (Ley 1581 de 2012). Los campos vacíos no se muestran.
export const LEGAL_ENTITY = {
  name: 'APX TECH SAS',
  nit: '', // p. ej. '901.234.567-8'
  address: '', // dirección de notificación
  city: '', // p. ej. 'Bogotá D.C., Colombia'
};

export const organizationJsonLd = {
  '@type': 'Organization',
  name: 'APX Tech',
  legalName: LEGAL_ENTITY.name,
  url: 'https://apxtech.com.co',
  logo: 'https://apxtech.com.co/favicon.svg',
  email: CONTACT.email,
  telephone: CONTACT.phoneDisplay,
  areaServed: 'CO',
  sameAs: Object.values(SOCIAL),
};
