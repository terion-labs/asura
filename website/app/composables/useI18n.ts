import { getCachedMessages } from '~/i18n/loader'
import {
  locales,
  localizePath,
  stripLocalePrefix,
  type LocaleCode,
  type LocaleInfo,
} from '~/i18n/locales'
import type { SiteMessages } from '~/i18n/types'
import {
  baseFileProviders,
  baseNetworkRoutes,
  baseProviders,
  databases,
  providersComingSoon,
} from '~/content/facts'

export function formatMessage(
  template: string,
  params?: Record<string, string | number>,
): string {
  if (!params) return template
  return template.replace(/\{(\w+)\}/g, (match, key: string) =>
    key in params ? String(params[key]) : match,
  )
}

export function useI18n() {
  const route = useRoute()

  const parsed = computed(() => stripLocalePrefix(route.path))
  const locale = computed<LocaleInfo>(() => parsed.value.locale)
  const canonicalPath = computed<string>(() => parsed.value.path)
  const m = computed<SiteMessages>(() => getCachedMessages(locale.value.code))

  function localePath(targetPath: string): string {
    return localizePath(targetPath, locale.value.code)
  }

  function switchLocalePath(targetCode: LocaleCode): string {
    return localizePath(canonicalPath.value, targetCode)
  }

  const localizedFacts = computed(() => {
    const f = m.value.facts
    const providers = [...baseProviders, f.providerOpenAiCompatible]
    const fileProviders = [f.fileProviderLocalDisk, ...baseFileProviders]
    const networkRoutes = [...baseNetworkRoutes, f.networkRouteTailscale, f.networkRouteProxy]
    return {
      databases,
      providers,
      providersComingSoon,
      fileProviders,
      networkRoutes,
      platforms: {
        shipped: f.platformShipped,
        linux: f.platformLinux,
        upcoming: f.platformUpcoming,
      },
    }
  })

  function buildArch(archKey: 'apple-silicon' | 'x64' | 'arm64'): string {
    return archKey === 'apple-silicon' ? m.value.facts.archAppleSilicon : archKey
  }

  function buildFits(fitsKey: 'macos' | 'debian' | 'fedora' | 'appimage' | 'tar'): string {
    const f = m.value.facts
    switch (fitsKey) {
      case 'macos': return f.fitsMacos
      case 'debian': return f.fitsDebian
      case 'fedora': return f.fitsFedora
      case 'appimage': return f.fitsAppImage
      case 'tar': return f.fitsTar
    }
  }

  return {
    locale,
    locales,
    canonicalPath,
    m,
    fmt: formatMessage,
    localePath,
    switchLocalePath,
    localizedFacts,
    buildArch,
    buildFits,
  }
}
