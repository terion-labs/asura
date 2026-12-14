<script setup lang="ts">
import { Check, ChevronDown, Globe } from '@lucide/vue'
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

function close() {
  open.value = false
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

function toggle() {
  open.value = !open.value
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

onMounted(() => {
  mounted.value = true
  document.addEventListener('pointerdown', onDocumentPointer)
  document.addEventListener('focusin', onDocumentFocus)
})

onBeforeUnmount(() => {
  document.removeEventListener('pointerdown', onDocumentPointer)
  document.removeEventListener('focusin', onDocumentFocus)
})
</script>

<template>
  <div
    ref="root"
    class="lang"
    :class="{ 'lang--open': open }"
    @keydown.esc="close(); trigger?.focus()"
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
      <ul class="lang__list">
        <li v-for="item in locales" :key="item.code">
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
  overflow: auto;
  padding: 8px;
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  box-shadow: 0 18px 42px rgba(32, 30, 27, 0.2);
}

.lang__list {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 2px 6px;
  margin: 0;
  padding: 0;
  list-style: none;
}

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

  .lang__list {
    grid-template-columns: 1fr;
  }
}
</style>
