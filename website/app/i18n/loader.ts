import { shallowReactive } from 'vue'
import en from './messages/en.json'
import { defaultLocale, localeByCode, type LocaleCode } from './locales'
import type { SiteMessages } from './types'

const modules = import.meta.glob<{ default: SiteMessages }>('./messages/*.json')

const cache = shallowReactive<Partial<Record<LocaleCode, SiteMessages>>>({
  [defaultLocale.code]: en,
})

const inflight = new Map<LocaleCode, Promise<SiteMessages>>()

export function getCachedMessages(code: LocaleCode): SiteMessages {
  return cache[code] ?? en
}

export async function loadLocaleMessages(code: LocaleCode): Promise<SiteMessages> {
  if (cache[code]) return cache[code]!
  const pending = inflight.get(code)
  if (pending) return pending

  const info = localeByCode(code)
  const slug = info.slug || 'en'
  const loader = modules[`./messages/${slug}.json`]
  if (!loader) {
    return en
  }

  const promise = loader()
    .then((mod) => {
      cache[code] = mod.default
      return mod.default
    })
    .finally(() => {
      inflight.delete(code)
    })

  inflight.set(code, promise)
  return promise
}
