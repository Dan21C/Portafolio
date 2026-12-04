// Sin dependencias de React: lo usan el componente <Seo> y los scripts de build.
export const SITE_URL = 'https://apxtech.com.co';
export const SITE_NAME = 'APX Tech';
export const DEFAULT_IMAGE = '/og-image.jpg';

export const absoluteUrl = (url) => (/^https?:\/\//.test(url) ? url : `${SITE_URL}${url.startsWith('/') ? '' : '/'}${url}`);
export const buildTitle = (title) => (title ? `${title} | ${SITE_NAME}` : `${SITE_NAME} | Experiencias interactivas, gamificación e IA`);

// URL pública de una página. Netlify sirve cada página pre-renderizada como carpeta y redirige
// /ruta a /ruta/ (301), así que el canonical, og:url, el JSON-LD y el sitemap usan la barra final:
// si apuntaran a /ruta, Google vería un canonical que redirige.
export const pageUrl = (path = '/') => {
  if (/^https?:\/\//.test(path)) return path;
  const clean = path.startsWith('/') ? path : `/${path}`;
  return `${SITE_URL}${clean === '/' || clean.endsWith('/') ? clean : `${clean}/`}`;
};
