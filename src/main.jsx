import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import App from './App.jsx'
import ErrorBoundary from './ErrorBoundary.jsx'
import { PrerenderDataProvider, readBrowserPrerenderData } from './prerender/PrerenderData'

// Las etiquetas pre-renderizadas en el build se quitan: desde aquí <Seo> controla el <head>.
document.head.querySelectorAll('[data-prerender]').forEach((node) => node.remove())

// El HTML pre-renderizado dentro de #root es para quien no ejecuta JavaScript;
// React lo reemplaza al montar. Sus datos se reutilizan para que la primera pintura sea la misma.
const prerendered = readBrowserPrerenderData()
const currentPath = window.location.pathname.replace(/\/+$/, '') || '/'
const initialData = prerendered?.path === currentPath ? prerendered : null

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <ErrorBoundary>
      <PrerenderDataProvider value={initialData}>
        <BrowserRouter><App /></BrowserRouter>
      </PrerenderDataProvider>
    </ErrorBoundary>
  </StrictMode>,
)
