import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { runInNewContext } from 'node:vm'
import { allContentPaths, locales, localePreferenceKey } from '../app/i18n/locales.ts'

const output = new URL('../.output/public/', import.meta.url)
const site = 'https://asura.sh'
const catalogs = new Map(locales.map(({ code, slug }) => {
  const file = new URL(`../app/i18n/messages/${slug || 'en'}.json`, import.meta.url)
  return [code, JSON.parse(readFileSync(file, 'utf8'))]
}))

const text = html => html.replace(/<[^>]+>/g, '').replace(/&#(\d+);/g, (_, n) => String.fromCodePoint(n))
  .replaceAll('&amp;', '&').replaceAll('&lt;', '<').replaceAll('&gt;', '>').replaceAll('&quot;', '"')
  .replaceAll('&#x27;', "'").replace(/\s+/g, '')

for (const path of allContentPaths) {
  const suffix = path === '/' ? '' : path
  const alternates = new Map(locales.map(({ code, slug }) =>
    [code, site + (slug ? '/' + slug : '') + suffix],
  ))
  alternates.set('x-default', site + suffix)

  for (const { code, slug } of locales) {
    const route = alternates.get(code).slice(site.length) || '/'
    const file = new URL(`.${route.replace(/\/$/, '')}/index.html`, output)
    const html = readFileSync(file, 'utf8')
    const messages = catalogs.get(code)
    const copy = path.startsWith('/for/') ? messages.useCases[path.slice(5)] : messages[path.slice(1) || 'home']
    const headline = copy.hero?.headline ?? copy.heroHeadline ?? copy.heroHeadline1
    const emphasis = copy.hero?.emphasis ?? copy.heroEmphasis ?? copy.heroHeadline2
    assert.equal(html.match(/<html\b[^>]*\blang="([^"]+)"/)?.[1], code, route)
    assert.equal(text(html.match(/<h1\b[^>]*>(.*?)<\/h1>/s)?.[1] ?? ''), text(headline + emphasis), route)
    assert.equal(text(html.match(/<title>(.*?)<\/title>/s)?.[1] ?? ''), text((copy.metaTitle ?? copy.pageTitle) + ' — Asura'), route)
    assert.ok(html.includes(`rel="canonical" href="${alternates.get(code)}"`), route)
    const actual = new Map(Array.from(html.matchAll(/<link rel="alternate" hreflang="([^"]+)" href="([^"]+)"/g), m => [m[1], m[2]]))
    assert.deepEqual(actual, alternates, route)
    assert.equal(html.includes('data-hid="detect-language"'), !slug, route)
  }
}
console.log(`Checked ${locales.length * allContentPaths.length} prerendered pages.`)

// Exercise the actual inline script from the build, without starting a web server.
const html = readFileSync(new URL('security/index.html', output), 'utf8')
const [, attributes, script] = html.match(/<script ([^>]*data-hid="detect-language"[^>]*)>(.*?)<\/script>/s)
const dataset = Object.fromEntries(Array.from(attributes.matchAll(/data-(\w+)="([^"]+)"/g), m => [m[1], m[2]]))
assert.equal(dataset.preference, localePreferenceKey)
function redirect(languages, saved) {
  const href = site + dataset.base + 'security?ref=test#credentials'
  let destination = href
  runInNewContext(script, {
    URL, document: { currentScript: { dataset } }, navigator: { languages },
    localStorage: { getItem: key => key === localePreferenceKey ? saved : null },
    location: { href, replace: url => { destination = url } },
  })
  return destination.slice((site + dataset.base).length)
}

for (const { code, slug } of locales) {
  const target = (slug ? slug + '/' : '') + 'security?ref=test#credentials'
  assert.equal(redirect([code]), target)
  assert.equal(redirect(['fr'], code.toLowerCase()), target)
}
for (const [tag, slug] of [['fr-CA', 'fr'], ['zh-CN', 'zh-hans'], ['zh-TW', 'zh-hant'], ['zh-HK', 'zh-hant'], ['pt-AO', 'pt-pt'], ['no-NO', 'nb']]) {
  assert.equal(redirect(['ar', tag, 'en']), slug + '/security?ref=test#credentials')
}
assert.equal(redirect(['ar'], 'unknown'), 'security?ref=test#credentials')
assert.equal(redirect(['en-GB', 'fr']), 'security?ref=test#credentials')
console.log('Browser preferences and manual language overrides passed.')
