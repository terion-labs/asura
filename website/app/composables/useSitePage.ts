import { siteUrl } from '~/content/facts'

export function useSitePage(name: string, description: string) {
  const title = `${name} — Asura`
  const url = siteUrl + useRoute().path.replace(/\/$/, '')
  useHead({ link: [{ rel: 'canonical', href: url }] })
  useSeoMeta({
    title, description, ogTitle: title, ogDescription: description,
    ogUrl: url, ogImage: `${siteUrl}/share.png`, ogSiteName: 'Asura',
    ogType: 'website', twitterCard: 'summary_large_image',
  })
}
