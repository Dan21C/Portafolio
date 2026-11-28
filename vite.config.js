import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'
import { validateFrontendProductionEnv } from './build/validateFrontendEnv.js'
import { cwd } from 'node:process'

// https://vite.dev/config/
export default defineConfig(({ mode, isSsrBuild }) => {
  const env = loadEnv(mode, cwd(), '')
  validateFrontendProductionEnv(mode, env, 'APX public')
  // El manifest le dice a scripts/seo-build.mjs qué CSS y JS necesita cada página perezosa.
  return { plugins: [react()], build: { manifest: !isSsrBuild } }
})
