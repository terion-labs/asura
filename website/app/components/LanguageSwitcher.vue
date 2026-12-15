<script setup lang="ts">
import { Check, ChevronDown, Globe, Search } from '@lucide/vue'
import { localePreferenceKey, type LocaleCode } from '~/i18n/locales'

const { locale, locales, m, switchLocalePath } = useI18n()

// The static HTML has no knowledge of a visitor's query or fragment.
const route = useRoute()
const mounted = ref(false)
const suffix = computed(() => mounted.value ? route.fullPath.slice(route.path.length) : '')

const root = ref<HTMLElement | null>(null)
const trigger = ref<HTMLButtonElement | null>(null)
const open = ref(false)
const menuId = useId()
const filter = ref<HTMLInputElement>()
const query = ref('')
const list = ref<HTMLUListElement>()

function normalize(value: string) {
  return value.trim().toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').replaceAll('_', '-')
}

const searchIndex = computed(() => {
  const names = ['en', locale.value.code].map(code => new Intl.DisplayNames(code, { type: 'language' }))
  return locales.map(item => ({
    item,
    terms: normalize([item.nativeName, item.code, ...names.map(n => n.of(item.code))].join(' ')),
  }))
})

const matches = computed(() => {
  const term = normalize(query.value)
  if (!term) return locales
  return searchIndex.value.filter(entry => entry.terms.includes(term)).map(entry => entry.item)
})

function firstResult(event: KeyboardEvent) {
  if (event.isComposing) return
  const link = list.value?.querySelector('a')
  if (event.key === 'Enter' && matches.value.length === 1) link?.click()
  else link?.focus()
}

// A native overlay scrollbar can disappear entirely on macOS. Keep a small
// draggable thumb in sync with the native list, including after a resize.
const thumb = ref({ top: 0, height: 0 })
function syncThumb() {
  const el = list.value!
  const { clientHeight, scrollHeight, scrollTop } = el
  const range = scrollHeight - clientHeight
  const height = range > 0 ? Math.max(22, clientHeight ** 2 / scrollHeight) : 0
  const progress = range > 0 ? Math.max(0, Math.min(1, scrollTop / range)) : 0
  thumb.value = { height, top: (clientHeight - height) * progress }
}

let grabOffset = 0
function drag(event: PointerEvent) {
  const track = event.currentTarget as HTMLElement
  if (!track.hasPointerCapture(event.pointerId)) return
  const el = list.value!
  const top = event.clientY - track.getBoundingClientRect().top - grabOffset
  el.scrollTop = top / (el.clientHeight - thumb.value.height) * (el.scrollHeight - el.clientHeight)
}

function startDrag(event: PointerEvent) {
  const track = event.currentTarget as HTMLElement
  const offset = event.clientY - track.getBoundingClientRect().top - thumb.value.top
  grabOffset = offset >= 0 && offset <= thumb.value.height ? offset : thumb.value.height / 2
  track.setPointerCapture(event.pointerId)
  drag(event)
}

watch([query, open], () => {
  if (!open.value || !list.value) return
  list.value.scrollTop = 0
  syncThumb()
}, { flush: 'post' })

function close() {
  open.value = false
  query.value = ''
}

function choose(code: LocaleCode, event: MouseEvent) {
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
  try {
    localStorage.setItem(localePreferenceKey, code.toLowerCase())
  } catch {
    // The link still works when the browser blocks persistent storage.
  }
  close()
}

async function toggle(event: MouseEvent) {
  if (open.value) return close()
  open.value = true
  await nextTick()
  // Let touch users browse without opening the on-screen keyboard.
  if (!event.detail || matchMedia('(pointer: fine)').matches) filter.value?.focus({ preventScroll: true })
}

function onDocumentPointer(event: PointerEvent) {
  if (open.value && root.value && !root.value.contains(event.target as Node)) {
    close()
  }
}

function onDocumentFocus(event: FocusEvent) {
  if (open.value && root.value && !root.value.contains(event.target as Node)) {
    close()
  }
}

let resize: ResizeObserver
onMounted(() => {
  mounted.value = true
  resize = new ResizeObserver(syncThumb)
  resize.observe(list.value!)
  document.addEventListener('pointerdown', onDocumentPointer)
  document.addEventListener('focusin', onDocumentFocus)
})

onBeforeUnmount(() => {
  resize.disconnect()
  document.removeEventListener('pointerdown', onDocumentPointer)
  document.removeEventListener('focusin', onDocumentFocus)
})
</script>

<template>
  <div
    ref="root"
    class="lang"
    :class="{ 'lang--open': open }"
    @keydown.esc.stop.prevent="close(); trigger?.focus()"
  >
    <button
      ref="trigger"
      type="button"
      class="lang__trigger"
      aria-haspopup="true"
      :aria-expanded="open"
      :aria-controls="menuId"
      :aria-label="`${m.common.languageAria}: ${locale.nativeName}`"
      :title="locale.nativeName"
      @click="toggle"
    >
      <Globe :size="16" aria-hidden="true" />
      <span class="lang__code">{{ locale.shortLabel }}</span>
      <ChevronDown class="lang__chev" :size="13" aria-hidden="true" />
    </button>

    <div
      v-show="open"
      :id="menuId"
      class="lang__menu"
      role="region"
      :aria-label="m.common.languageMenuAria"
    >
      <label class="lang__search">
        <Search :size="16" aria-hidden="true" />
        <input
          ref="filter"
          v-model="query"
          type="search"
          autocomplete="off"
          autocapitalize="off"
          spellcheck="false"
          :placeholder="m.common.languageSearch"
          :aria-label="m.common.languageSearch"
          @keydown.down.prevent="firstResult"
          @keydown.enter="firstResult"
        />
      </label>
      <div class="lang__results">
        <ul ref="list" class="lang__list" @scroll.passive="syncThumb">
          <li v-for="item in matches" :key="item.code">
            <NuxtLink
              :to="switchLocalePath(item.code) + suffix"
              :lang="item.code"
              :hreflang="item.code"
              class="lang__item"
              :class="{ 'lang__item--active': item.code === locale.code }"
              :aria-current="item.code === locale.code ? 'page' : undefined"
              @click="choose(item.code, $event)"
            >
              <span>{{ item.nativeName }}</span>
              <Check v-if="item.code === locale.code" :size="14" aria-hidden="true" />
            </NuxtLink>
          </li>
        </ul>
        <div
          v-show="thumb.height"
          class="lang__track"
          aria-hidden="true"
          @pointerdown.prevent="startDrag"
          @pointermove="drag"
        >
          <span :style="{ top: thumb.top + 'px', height: thumb.height + 'px' }" />
        </div>
      </div>
      <p v-if="!matches.length" class="lang__empty" role="status">{{ m.common.languageNoResults }}</p>
    </div>
  </div>
</template>

<style scoped>
.lang {
  position: relative;
  flex: none;
}

.lang__trigger {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  height: 36px;
  padding: 0 9px;
  border: 0;
  border-radius: var(--radius);
  background: transparent;
  color: inherit;
  font-size: 13px;
  font-weight: 550;
  white-space: nowrap;
}

.lang__code {
  font-family: var(--mono);
  font-size: 11.5px;
  letter-spacing: 0.02em;
}

.lang__chev {
  opacity: 0.7;
  transition: transform 0.15s ease;
}

.lang--open .lang__chev {
  transform: rotate(180deg);
}

@media (hover: hover) and (pointer: fine) {
  .lang__trigger:hover {
    background: var(--surface-2);
  }
}

.lang__menu {
  position: absolute;
  top: calc(100% + 10px);
  right: 0;
  z-index: 40;
  width: min(440px, calc(100vw - 2 * var(--gutter)));
  max-height: min(65dvh, 420px);
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 8px;
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  box-shadow: 0 18px 42px rgba(32, 30, 27, 0.2);
}

.lang__search {
  display: flex;
  align-items: center;
  gap: 9px;
  padding: 0 10px;
  color: var(--faint);
  border: 1px solid var(--line-soft);
  border-radius: 4px;
  background: var(--bg);
}
.lang__search:focus-within { border-color: var(--line); }
.lang__search input {
  width: 100%;
  min-width: 0;
  padding: 9px 0;
  border: 0;
  outline: none;
  background: transparent;
  font: 14px var(--sans);
  color: var(--text);
}
.lang__search input::placeholder { color: var(--faint); }
.lang__empty { padding: 12px; font-size: 14px; text-align: center; color: var(--muted); }

.lang__results {
  position: relative;
  display: flex;
  min-height: 0;
}
.lang__track {
  position: absolute;
  inset: 0 -4px 0 auto;
  width: 14px;
  cursor: pointer;
  touch-action: none;
}
.lang__track::before,
.lang__track span {
  position: absolute;
  left: 5px;
  width: 4px;
  border-radius: 4px;
}
.lang__track::before {
  content: '';
  inset-block: 0;
  background: var(--line-soft);
}
.lang__track span { background: var(--faint); }
.lang__track:hover span { background: var(--muted); }

.lang__list {
  width: 100%;
  overflow-y: auto;
  overscroll-behavior: contain;
  scrollbar-width: none;
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 2px 6px;
  margin: 0;
  padding: 0 10px 0 0;
  list-style: none;
}

.lang__list::-webkit-scrollbar { display: none; }

.lang__item {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 8px 10px;
  border-radius: 4px;
  text-decoration: none;
  font-size: 13.5px;
  font-weight: 450;
  color: var(--muted);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.lang__item:hover,
.lang__item:focus-visible {
  background: var(--surface-2);
  color: var(--text);
}

.lang__item--active {
  background: var(--accent-soft);
  color: var(--accent);
  font-weight: 600;
}

.lang__item svg {
  flex: none;
}

@media (max-width: 860px) {
  .lang__menu {
    position: fixed;
    right: var(--gutter);
    top: 76px;
    max-height: 70dvh;
  }
}

@media (max-width: 520px) {
  .lang__code,
  .lang__chev {
    display: none;
  }

  .lang__trigger {
    width: 36px;
    justify-content: center;
    padding: 0;
  }

  .lang__search input { font-size: 16px; }

  .lang__list {
    grid-template-columns: 1fr;
  }
}
</style>
