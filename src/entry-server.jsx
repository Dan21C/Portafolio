// Render en el build (vite build --ssr): lo usa scripts/seo-build.mjs para dejar el
// contenido de cada ruta dentro de <div id="root">, legible sin JavaScript para
// buscadores, LinkedIn, WhatsApp y asistentes de IA.
import { StrictMode } from 'react';
import { prerenderToNodeStream } from 'react-dom/static';
import { StaticRouter } from 'react-router-dom';
import App from './App.jsx';
import { PrerenderDataProvider } from './prerender/PrerenderData';
import { catalogRepository } from './modules/catalog/repositories/catalogRepositories';

const CATALOG_PAGE_SIZE = 8;

/** Datos que la ruta necesita para pintarse completa (solo rutas del catálogo). */
export async function loadRouteData(path) {
  if (!path.startsWith('/productos')) return null;
  const categories = await catalogRepository.getCategories();
  if (path === '/productos') {
    const page = await catalogRepository.getSolutionsPage({ sort: 'featured', page: 1, pageSize: CATALOG_PAGE_SIZE });
    return { categories, solutions: page.items, page };
  }
  const categoryMatch = path.match(/^\/productos\/categoria\/([^/]+)$/);
  if (categoryMatch) {
    const category = await catalogRepository.getCategoryBySlug(categoryMatch[1]);
    if (!category) return { categories };
    const { items } = await catalogRepository.getSolutionsPage({ categorySlug: category.slug, page: 1, pageSize: 100, sort: 'order' });
    return { categories, category, items, solutions: items };
  }
  const solutionMatch = path.match(/^\/productos\/([^/]+)$/);
  if (solutionMatch) {
    const solution = await catalogRepository.getSolutionBySlug(solutionMatch[1]);
    if (!solution) return { categories };
    const category = categories.find((item) => item.id === solution.categoryId);
    let related = [];
    if (category) {
      const { items } = await catalogRepository.getSolutionsPage({ categorySlug: category.slug, page: 1, pageSize: 100, sort: 'order' });
      related = solution.relatedSolutionIds?.length
        ? items.filter((item) => solution.relatedSolutionIds.includes(item.id))
        : items.filter((item) => item.id !== solution.id).slice(0, 4);
    }
    return { categories, solution, related, solutions: [solution, ...related] };
  }
  return { categories };
}

/** Rutas del catálogo para pre-renderizar y para el sitemap (API en producción, datos de prueba en local). */
export async function listCatalogRoutes() {
  const routes = [];
  for (const category of await catalogRepository.getCategories()) {
    routes.push({ path: `/productos/categoria/${category.slug}`, priority: '0.7' });
  }
  for (let page = 1, totalPages = 1; page <= totalPages; page += 1) {
    const result = await catalogRepository.getSolutionsPage({ page, pageSize: 100, sort: 'order' });
    totalPages = result.totalPages || 1;
    for (const item of result.items) routes.push({ path: `/productos/${item.slug}`, priority: '0.7' });
  }
  return routes;
}

/** HTML de la ruta. Espera a que carguen las páginas perezosas (catálogo). */
export async function render(path, data) {
  const { prelude } = await prerenderToNodeStream(
    <StrictMode>
      <PrerenderDataProvider value={data ? { path, data } : null}>
        <StaticRouter location={path}>
          <App />
        </StaticRouter>
      </PrerenderDataProvider>
    </StrictMode>,
  );
  let html = '';
  for await (const chunk of prelude) html += chunk;
  return html;
}
