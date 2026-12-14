import { readFileSync, existsSync } from 'node:fs'
import { resolve, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'

const __dirname = dirname(fileURLToPath(import.meta.url))
const messagesDir = resolve(__dirname, '../app/i18n/messages')

const expectedSlugs = [
  'en',
  'cs',
  'da',
  'de',
  'el',
  'es',
  'fi',
  'fr',
  'hu',
  'id',
  'it',
  'ja',
  'ko',
  'nb',
  'nl',
  'pl',
  'pt-br',
  'pt-pt',
  'ro',
  'ru',
  'sv',
  'th',
  'tr',
  'uk',
  'vi',
  'zh-hans',
  'zh-hant',
]

const enPath = resolve(messagesDir, 'en.json')
const en = JSON.parse(readFileSync(enPath, 'utf8'))

function extractPlaceholders(str) {
  return [...str.matchAll(/\{(\w+)\}/g)].map(m => m[1]).sort()
}

function extractLinkKeys(str) {
  return [...str.matchAll(/\[[^\]]+\]\(([^)]+)\)/g)].map(m => m[1]).sort()
}

function compareNode(ref, target, path, errors) {
  if (typeof ref === 'string') {
    if (typeof target !== 'string') {
      errors.push(`${path}: expected string, got ${typeof target}`)
      return
    }
    if (target.trim().length === 0) {
      errors.push(`${path}: empty translation`)
      return
    }
    const refPh = extractPlaceholders(ref)
    const tgtPh = extractPlaceholders(target)
    if (JSON.stringify(refPh) !== JSON.stringify(tgtPh)) {
      errors.push(`${path}: placeholder mismatch (expected [${refPh.join(', ')}], got [${tgtPh.join(', ')}])`)
    }
    const refLinks = extractLinkKeys(ref)
    const tgtLinks = extractLinkKeys(target)
    if (JSON.stringify(refLinks) !== JSON.stringify(tgtLinks)) {
      errors.push(`${path}: link key mismatch (expected [${refLinks.join(', ')}], got [${tgtLinks.join(', ')}])`)
    }
    return
  }

  if (Array.isArray(ref)) {
    if (!Array.isArray(target)) {
      errors.push(`${path}: expected array, got ${typeof target}`)
      return
    }
    if (target.length !== ref.length) {
      errors.push(`${path}: array length mismatch (expected ${ref.length}, got ${target.length})`)
      return
    }
    for (let i = 0; i < ref.length; i++) {
      compareNode(ref[i], target[i], `${path}[${i}]`, errors)
    }
    return
  }

  if (ref && typeof ref === 'object') {
    if (!target || typeof target !== 'object' || Array.isArray(target)) {
      errors.push(`${path}: expected object`)
      return
    }
    const refKeys = Object.keys(ref)
    const tgtKeys = Object.keys(target)
    for (const key of refKeys) {
      if (!(key in target)) {
        errors.push(`${path ? `${path}.` : ''}${key}: missing key`)
      } else {
        compareNode(ref[key], target[key], `${path ? `${path}.` : ''}${key}`, errors)
      }
    }
    for (const key of tgtKeys) {
      if (!(key in ref)) {
        errors.push(`${path ? `${path}.` : ''}${key}: unexpected extra key`)
      }
    }
  }
}

const requested = process.argv.slice(2)
const slugsToCheck = requested.length > 0 ? requested : expectedSlugs

let totalErrors = 0
for (const slug of slugsToCheck) {
  const filePath = resolve(messagesDir, `${slug}.json`)
  if (!existsSync(filePath)) {
    console.error(`[FAIL] ${slug}.json: file not found`)
    totalErrors++
    continue
  }
  let data
  try {
    data = JSON.parse(readFileSync(filePath, 'utf8'))
  } catch (err) {
    console.error(`[FAIL] ${slug}.json: invalid JSON (${err.message})`)
    totalErrors++
    continue
  }
  const errors = []
  compareNode(en, data, '', errors)
  if (errors.length > 0) {
    console.error(`[FAIL] ${slug}.json (${errors.length} errors):`)
    for (const e of errors.slice(0, 25)) {
      console.error(`  - ${e}`)
    }
    if (errors.length > 25) {
      console.error(`  ... and ${errors.length - 25} more`)
    }
    totalErrors += errors.length
  } else {
    console.log(`[OK] ${slug}.json`)
  }
}

if (totalErrors > 0) {
  process.exit(1)
}
console.log(`\nValidated ${slugsToCheck.length} locale file(s) successfully.`)
