// Post-build SEO (corre después de `vite build` y `vite build --ssr src/entry-server.jsx`):
// 1. Escribe dist/<ruta>/index.html con el contenido de la página ya renderizado dentro de
//    <div id="root"> y con título, descripción, canonical, Open Graph y JSON-LD en el <head>,
//    para buscadores, LinkedIn, WhatsApp y asistentes de IA, que no ejecutan JavaScript.
// 2. Escribe dist/app-shell.html (sin contenido) para las rutas que no se pre-renderizan.
// 3. Genera dist/sitemap.xml con las rutas fijas y las del catálogo.
import { mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';
import { resolve } from 'node:path';
import { SITE_URL } from '../src/seo/meta.js';
import { servicePages, staticPages } from '../src/seo/pages.js';

const today = new Date().toISOString().slice(0, 10);
const server = await import(pathToFileURL(resolve('dist-ssr/entry-server.js')).href);

const routes = [
  { ...staticPages.home, priority: '1.0', changefreq: 'weekly' },
  { ...staticPages.catalog, priority: '0.9', changefreq: 'weekly' },
  ...Object.values(servicePages).map((page) => ({ ...page, priority: '0.8' })),
  { ...staticPages.privacy, priority: '0.2', changefreq: 'yearly' },
  { ...staticPages.terms, priority: '0.2', changefreq: 'yearly' },
];

let catalogRoutes = [];
try {
  catalogRoutes = await server.listCatalogRoutes();
} catch (error) {
  console.warn(`[seo] No se pudo leer el catálogo, se generan solo rutas fijas: ${error.message}`);
}

// Páginas del catálogo que se cargan de forma perezosa: su CSS y su JS se enlazan en el HTML
// para que el contenido pre-renderizado se vea con estilos desde el primer momento.
const manifest = JSON.parse(await readFile('dist/.vite/manifest.json', 'utf8'));
const lazyModules = (path) => {
  if (!path.startsWith('/productos')) return [];
  const page = path === '/productos' ? 'CatalogPage' : path.startsWith('/productos/categoria/') ? 'CategoryPage' : 'SolutionPage';
  return ['src/modules/catalog/hooks/CatalogContext.jsx', `src/modules/catalog/pages/${page}.jsx`];
};
function assetsFor(keys) {
  const css = new Set(); const js = new Set(); const seen = new Set();
  const visit = (key) => {
    const entry = manifest[key];
    if (!entry || seen.has(key) || entry.isEntry) return;
    seen.add(key);
    js.add(entry.file);
    entry.css?.forEach((file) => css.add(file));
    entry.imports?.forEach(visit);
  };
  keys.forEach(visit);
  return [
    ...[...css].map((file) => `<link data-prerender rel="stylesheet" href="/${file}" />`),
    ...[...js].map((file) => `<link data-prerender rel="modulepreload" href="/${file}" />`),
  ];
}

// React deja <title>, <meta>, <link> y JSON-LD al principio del HTML: van al <head>.
const HOISTED = /^(?:<title>[\s\S]*?<\/title>|<meta [^>]*\/>|<link [^>]*\/>|<script type="application\/ld\+json">[\s\S]*?<\/script>)/;
function splitHoisted(html) {
  const head = [];
  let rest = html;
  for (let match = rest.match(HOISTED); match; match = rest.match(HOISTED)) {
    // De las imágenes, solo se precarga la principal (fetchPriority="high"); el resto carga a su ritmo.
    const skip = /^<link rel="preload" as="image"/.test(match[0]) && !/fetchPriority="high"/.test(match[0]);
    if (!skip) head.push(match[0].replace(/^<(\w+)/, '<$1 data-prerender'));
    rest = rest.slice(match[0].length);
  }
  return { head, body: rest };
}

const jsonForScript = (value) => JSON.stringify(value).replace(/</g, '\\u003c');
const template = await readFile('dist/index.html', 'utf8');
if (!template.includes('<div id="root"></div>')) throw new Error('[seo] dist/index.html no tiene <div id="root"></div>');
await writeFile('dist/app-shell.html', template);

let failures = 0;
for (const route of [...routes, ...catalogRoutes]) {
  let data = null;
  try {
    data = await server.loadRouteData(route.path);
  } catch (error) {
    console.warn(`[seo] Sin datos para ${route.path}: ${error.message}`);
  }
  let html;
  try {
    html = await server.render(route.path, data);
  } catch (error) {
    failures += 1;
    console.error(`[seo] No se pudo pre-renderizar ${route.path}: ${error.message}`);
    continue;
  }
  const { head, body } = splitHoisted(html);
  const headTags = [...head, ...assetsFor(lazyModules(route.path))].map((line) => `    ${line}`).join('\n');
  const dataScript = data ? `<script type="application/json" id="apx-prerender-data">${jsonForScript({ path: route.path, data })}</script>` : '';
  const page = template
    .replace('</head>', `${headTags}\n  </head>`)
    .replace('<div id="root"></div>', `<div id="root">${body}</div>${dataScript}`);
  const dir = route.path === '/' ? 'dist' : `dist${route.path}`;
  await mkdir(dir, { recursive: true });
  await writeFile(`${dir}/index.html`, page);
}

const escape = (value) => String(value).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
const xml = `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${[...routes, ...catalogRoutes].map(({ path, priority, changefreq = 'monthly' }) => `  <url>
    <loc>${escape(SITE_URL + path)}</loc>
    <lastmod>${today}</lastmod>
    <changefreq>${changefreq}</changefreq>
    <priority>${priority}</priority>
  </url>`).join('\n')}
</urlset>
`;

await writeFile('dist/sitemap.xml', xml);
await rm('dist/.vite', { recursive: true, force: true });
console.log(`[seo] ${routes.length + catalogRoutes.length - failures} páginas pre-renderizadas y en el sitemap (${catalogRoutes.length} del catálogo)`);
if (failures) process.exitCode = 1;
