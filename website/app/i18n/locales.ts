// Matches the 27 production languages shipped in the Asura desktop app:
// src/Asura.Application/Localization/LocaleResolution.cs

interface LocaleDefinition {
  /** Canonical BCP-47 tag (matches app locale code and <html lang> / hreflang). */
  readonly code: string
  /** Lowercase URL path prefix; empty string for the default English locale. */
  readonly slug: string
  /** Native language name as shown in the language switcher. */
  readonly nativeName: string
  /** Short label shown on the compact header trigger. */
  readonly shortLabel: string
  /** OpenGraph og:locale identifier. */
  readonly ogLocale: string
}

export const locales = [
  { code: 'en', slug: '', nativeName: 'English', shortLabel: 'EN', ogLocale: 'en_US' },
  { code: 'cs', slug: 'cs', nativeName: 'Čeština', shortLabel: 'CS', ogLocale: 'cs_CZ' },
  { code: 'da', slug: 'da', nativeName: 'Dansk', shortLabel: 'DA', ogLocale: 'da_DK' },
  { code: 'de', slug: 'de', nativeName: 'Deutsch', shortLabel: 'DE', ogLocale: 'de_DE' },
  { code: 'el', slug: 'el', nativeName: 'Ελληνικά', shortLabel: 'EL', ogLocale: 'el_GR' },
  { code: 'es', slug: 'es', nativeName: 'Español', shortLabel: 'ES', ogLocale: 'es_ES' },
  { code: 'fi', slug: 'fi', nativeName: 'Suomi', shortLabel: 'FI', ogLocale: 'fi_FI' },
  { code: 'fr', slug: 'fr', nativeName: 'Français', shortLabel: 'FR', ogLocale: 'fr_FR' },
  { code: 'hu', slug: 'hu', nativeName: 'Magyar', shortLabel: 'HU', ogLocale: 'hu_HU' },
  { code: 'id', slug: 'id', nativeName: 'Bahasa Indonesia', shortLabel: 'ID', ogLocale: 'id_ID' },
  { code: 'it', slug: 'it', nativeName: 'Italiano', shortLabel: 'IT', ogLocale: 'it_IT' },
  { code: 'ja', slug: 'ja', nativeName: '日本語', shortLabel: 'JA', ogLocale: 'ja_JP' },
  { code: 'ko', slug: 'ko', nativeName: '한국어', shortLabel: 'KO', ogLocale: 'ko_KR' },
  { code: 'nb', slug: 'nb', nativeName: 'Norsk bokmål', shortLabel: 'NB', ogLocale: 'nb_NO' },
  { code: 'nl', slug: 'nl', nativeName: 'Nederlands', shortLabel: 'NL', ogLocale: 'nl_NL' },
  { code: 'pl', slug: 'pl', nativeName: 'Polski', shortLabel: 'PL', ogLocale: 'pl_PL' },
  { code: 'pt-BR', slug: 'pt-br', nativeName: 'Português (Brasil)', shortLabel: 'PT-BR', ogLocale: 'pt_BR' },
  { code: 'pt-PT', slug: 'pt-pt', nativeName: 'Português (Portugal)', shortLabel: 'PT-PT', ogLocale: 'pt_PT' },
  { code: 'ro', slug: 'ro', nativeName: 'Română', shortLabel: 'RO', ogLocale: 'ro_RO' },
  { code: 'ru', slug: 'ru', nativeName: 'Русский', shortLabel: 'RU', ogLocale: 'ru_RU' },
  { code: 'sv', slug: 'sv', nativeName: 'Svenska', shortLabel: 'SV', ogLocale: 'sv_SE' },
  { code: 'th', slug: 'th', nativeName: 'ไทย', shortLabel: 'TH', ogLocale: 'th_TH' },
  { code: 'tr', slug: 'tr', nativeName: 'Türkçe', shortLabel: 'TR', ogLocale: 'tr_TR' },
  { code: 'uk', slug: 'uk', nativeName: 'Українська', shortLabel: 'UK', ogLocale: 'uk_UA' },
  { code: 'vi', slug: 'vi', nativeName: 'Tiếng Việt', shortLabel: 'VI', ogLocale: 'vi_VN' },
  { code: 'zh-Hans', slug: 'zh-hans', nativeName: '简体中文', shortLabel: '简中', ogLocale: 'zh_CN' },
  { code: 'zh-Hant', slug: 'zh-hant', nativeName: '繁體中文', shortLabel: '繁中', ogLocale: 'zh_TW' },
] as const satisfies readonly LocaleDefinition[]

export type LocaleInfo = (typeof locales)[number]
export type LocaleCode = LocaleInfo['code']

export const defaultLocale = locales[0]
export const localePreferenceKey = 'asura-language'

export const nonDefaultLocaleSlugs: readonly string[] = locales
  .filter(item => item.slug !== '')
  .map(item => item.slug)

export const localeRouteParamPattern = nonDefaultLocaleSlugs.join('|')

const bySlug = new Map<string, LocaleInfo>(
  locales.filter(item => item.slug !== '').map(item => [item.slug, item]),
)

const byCode = new Map<string, LocaleInfo>(
  locales.map(item => [item.code.toLowerCase(), item]),
)

export function localeBySlug(slug: string | undefined): LocaleInfo {
  if (!slug) return defaultLocale
  return bySlug.get(slug.toLowerCase()) ?? defaultLocale
}

export function localeByCode(code: string | undefined): LocaleInfo {
  if (!code) return defaultLocale
  return byCode.get(code.toLowerCase()) ?? defaultLocale
}

/**
 * Splits a route path into its active locale and canonical (unprefixed) path.
 * Example: "/de/for/devops" -> { locale: de, path: "/for/devops" }
 * Example: "/de" -> { locale: de, path: "/" }
 * Example: "/workspace" -> { locale: en, path: "/workspace" }
 */
export function stripLocalePrefix(rawPath: string): { locale: LocaleInfo; path: string } {
  const normalized = rawPath.startsWith('/') ? rawPath : `/${rawPath}`
  const segments = normalized.split('/')
  const first = (segments[1] ?? '').toLowerCase()
  const matched = bySlug.get(first)
  if (!matched) {
    return { locale: defaultLocale, path: normalized === '/' ? '/' : normalized.replace(/\/+$/, '') }
  }
  const rest = `/${segments.slice(2).join('/')}`.replace(/\/+$/, '') || '/'
  return { locale: matched, path: rest }
}

/**
 * Prefixes a canonical path (which may include #hash or ?query) for a target locale.
 */
export function localizePath(targetPath: string, code: LocaleCode): string {
  const hashIndex = targetPath.indexOf('#')
  const hash = hashIndex >= 0 ? targetPath.slice(hashIndex) : ''
  const withoutHash = hashIndex >= 0 ? targetPath.slice(0, hashIndex) : targetPath

  const queryIndex = withoutHash.indexOf('?')
  const query = queryIndex >= 0 ? withoutHash.slice(queryIndex) : ''
  const rawPathname = queryIndex >= 0 ? withoutHash.slice(0, queryIndex) : withoutHash

  const { path: canonicalPath } = stripLocalePrefix(rawPathname || '/')
  const target = localeByCode(code)

  if (!target.slug) {
    return `${canonicalPath}${query}${hash}`
  }
  const prefixed = canonicalPath === '/' ? `/${target.slug}` : `/${target.slug}${canonicalPath}`
  return `${prefixed}${query}${hash}`
}

export const allContentPaths = [
  '/',
  '/workspace',
  '/ai',
  '/security',
  '/start',
  '/for/remote-servers',
  '/for/devops',
  '/for/client-work',
  '/for/full-stack',
  '/for/ai-agent',
] as const

export function getAllPrerenderRoutes(): string[] {
  const routes: string[] = ['/404.html']
  for (const locale of locales) {
    for (const path of allContentPaths) {
      routes.push(localizePath(path, locale.code))
    }
  }
  return routes
}
