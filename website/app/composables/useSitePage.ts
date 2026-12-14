import type { MaybeRefOrGetter } from 'vue'
import { siteUrl } from '~/content/facts'
import { defaultLocale, locales, localizePath } from '~/i18n/locales'

export function useSitePage(
  name: MaybeRefOrGetter<string>,
  description: MaybeRefOrGetter<string>,
) {
  const { locale, canonicalPath } = useI18n()

  const title = computed(() => `${toValue(name)} — Asura`)
  const desc = computed(() => toValue(description))
  const currentUrl = computed(() => {
    const localized = localizePath(canonicalPath.value, locale.value.code)
    return localized === '/' ? siteUrl : `${siteUrl}${localized}`
  })

  const alternateLinks = computed(() => {
    const path = canonicalPath.value
    const links = locales.map((item) => {
      const localized = localizePath(path, item.code)
      return {
        key: `hreflang-${item.code}`,
        rel: 'alternate',
        hreflang: item.code,
        href: localized === '/' ? siteUrl : `${siteUrl}${localized}`,
      }
    })
    const defaultLocalized = localizePath(path, defaultLocale.code)
    links.push({
      key: 'hreflang-x-default',
      rel: 'alternate',
      hreflang: 'x-default',
      href: defaultLocalized === '/' ? siteUrl : `${siteUrl}${defaultLocalized}`,
    })
    return links
  })

  useHead({
    htmlAttrs: { lang: () => locale.value.code },
    link: () => [
      { key: 'canonical', rel: 'canonical', href: currentUrl.value },
      ...alternateLinks.value,
    ],
  })

  useSeoMeta({
    title,
    description: desc,
    ogTitle: title,
    ogDescription: desc,
    ogUrl: currentUrl,
    ogLocale: () => locale.value.ogLocale,
    ogImage: `${siteUrl}/share.png`,
    ogSiteName: 'Asura',
    ogType: 'website',
    twitterCard: 'summary_large_image',
  })
}
