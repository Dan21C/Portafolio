import { createContext, useContext } from 'react';

/**
 * Datos de la ruta que se pre-renderizó en el build ({ path, data }).
 * En el servidor llegan como prop del render; en el navegador se leen una vez del
 * <script id="apx-prerender-data"> que deja scripts/seo-build.mjs en el HTML.
 * Así la primera pintura del cliente coincide con el HTML pre-renderizado y no
 * pasa por un esqueleto de carga.
 */
const PrerenderDataContext = createContext(null);

export const PrerenderDataProvider = PrerenderDataContext.Provider;

export function readBrowserPrerenderData() {
  if (typeof document === 'undefined') return null;
  const node = document.getElementById('apx-prerender-data');
  if (!node) return null;
  try {
    return JSON.parse(node.textContent);
  } catch {
    return null;
  }
}

/** Datos pre-renderizados si son de `path`; con `path` omitido, los de cualquier ruta. */
export function usePrerenderData(path) {
  const entry = useContext(PrerenderDataContext);
  if (!entry?.data) return null;
  if (path !== undefined && entry.path !== path) return null;
  return entry.data;
}
