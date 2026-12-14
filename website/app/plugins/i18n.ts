import { loadLocaleMessages } from '~/i18n/loader'
import { stripLocalePrefix } from '~/i18n/locales'

export default defineNuxtPlugin(async (nuxtApp) => {
  const router = useRouter()
  const initialPath = router.currentRoute.value?.path ?? '/'
  const { locale } = stripLocalePrefix(initialPath)
  await loadLocaleMessages(locale.code)

  router.beforeResolve(async (to) => {
    const { locale: nextLocale } = stripLocalePrefix(to.path)
    await loadLocaleMessages(nextLocale.code)
  })
})
