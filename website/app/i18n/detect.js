// Inlined in the head of unprefixed pages only, before the English body paints.
// The build supplies the allowed URL slugs. Never use a raw browser or storage
// value as a redirect destination.
;(() => {
  const { slugs, base, preference } = document.currentScript.dataset
  const supported = new Set(slugs.split(' '))
  let selected
  try {
    selected = localStorage.getItem(preference)
  } catch {
    // Browsing with storage disabled still supports language detection.
  }

  if (!supported.has(selected)) {
    for (const tag of navigator.languages?.length ? navigator.languages : [navigator.language]) {
      try {
        const locale = new Intl.Locale(tag)
        let slug = locale.language
        if (slug === 'pt') slug = locale.region === 'BR' ? 'pt-br' : 'pt-pt'
        if (slug === 'zh') slug = locale.maximize().script === 'Hant' ? 'zh-hant' : 'zh-hans'
        if (slug === 'no') slug = 'nb'
        if (supported.has(slug)) {
          selected = slug
          break
        }
      } catch {
        // Skip malformed tags and try the next preference.
      }
    }
  }

  if (!supported.has(selected) || selected === 'en') return
  const url = new URL(location.href)
  const path = url.pathname.slice(base.length)
  url.pathname = base + selected + '/' + path
  location.replace(url.href)
})()
