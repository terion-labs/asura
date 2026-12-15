import type { NuxtPage } from 'nuxt/schema'
import { getAllPrerenderRoutes, localeRouteParamPattern } from './app/i18n/locales'

// asura.sh serves the site at the domain root. Override for preview subpaths.
const baseURL = process.env.NUXT_APP_BASE_URL ?? '/'

function addLocalizedPages(pages: NuxtPage[]) {
  const prefix = `/:locale(${localeRouteParamPattern})`
  const localized: NuxtPage[] = []
  for (const page of pages) {
    if (!page.path || page.path.startsWith('/:locale(')) continue
    localized.push({
      ...page,
      name: page.name ? `localized-${page.name}` : undefined,
      path: page.path === '/' ? prefix : `${prefix}${page.path}`,
    })
  }
  pages.push(...localized)
}

export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  ssr: true,
  // Something else on this machine polls localhost:3000 (a VS Code
  // extension's /api/board); its dropped connections crash-loop the dev
  // server. Any quiet port works.
  devServer: { port: 4180 },
  devtools: { enabled: false },
  css: ['~/assets/css/main.css'],
  hooks: {
    'pages:extend'(pages) {
      addLocalizedPages(pages)
    },
  },
  app: {
    baseURL,
    buildAssetsDir: 'assets',
    head: {
      htmlAttrs: { lang: 'en' },
      link: [
        { rel: 'icon', type: 'image/svg+xml', href: `${baseURL}favicon.svg` },
        { rel: 'apple-touch-icon', href: `${baseURL}icon.png` },
      ],
      meta: [
        { name: 'theme-color', content: '#f7f8f8' },
        { name: 'viewport', content: 'width=device-width, initial-scale=1' },
      ],
    },
  },
  nitro: {
    preset: 'static',
    prerender: {
      crawlLinks: true,
      routes: getAllPrerenderRoutes(),
    },
  },
  experimental: { payloadExtraction: false },
})
