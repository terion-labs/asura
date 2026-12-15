<script setup lang="ts">
import { ChevronDown, Menu, Moon, Sun, X } from '@lucide/vue'
import { repoUrl } from '~/content/facts'
import { useLocalizedUseCases } from '~/content/use-cases'

const { m, localePath } = useI18n()
const { useCases } = useLocalizedUseCases()

const dark = ref(false)
const themeKey = 'asura-theme'
let system: MediaQueryList
let followSystem = true

// Set the initial palette before the static page paints, including when
// storage access is restricted. The button syncs after hydration.
useHead({
  script: [{
    key: 'asura-theme',
    innerHTML: `(function(){
      var theme;
      try { theme = localStorage.getItem('${themeKey}') } catch {}
      if (theme !== 'dark' && theme !== 'light')
        theme = matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
      document.documentElement.dataset.theme = theme;
    })()`,
  }],
  meta: [{ name: 'theme-color', content: () => dark.value ? '#131313' : '#f7f8f8' }],
})

function applyTheme(isDark: boolean) {
  dark.value = isDark
  document.documentElement.dataset.theme = isDark ? 'dark' : 'light'
}

function onSystemChange() {
  if (followSystem) applyTheme(system.matches)
}

function toggleTheme() {
  applyTheme(!dark.value)
  followSystem = false
  try { localStorage.setItem(themeKey, document.documentElement.dataset.theme!) } catch {
    // Private browsing can restrict storage. The current tab still switches.
  }
}

const open = ref(false)
const cases = ref<HTMLDetailsElement>()
const trigger = ref<HTMLButtonElement>()

function close() {
  if (cases.value) cases.value.open = false
  open.value = false
}

function followLink(e: MouseEvent) {
  if ((e.target as Element).closest('a')) close()
}

function outside(e: Event) {
  const target = e.target as Element
  if (!target.closest('.header') || target.closest('.lang')) close()
  else if (cases.value && !cases.value.contains(target)) cases.value.open = false
}

onMounted(() => {
  system = matchMedia('(prefers-color-scheme: dark)')
  try { followSystem = !['light', 'dark'].includes(localStorage.getItem(themeKey) ?? '') } catch {}
  applyTheme(followSystem ? system.matches : document.documentElement.dataset.theme === 'dark')
  system.addEventListener('change', onSystemChange)
  document.addEventListener('pointerdown', outside)
  document.addEventListener('focusin', outside)
})
onBeforeUnmount(() => {
  system.removeEventListener('change', onSystemChange)
  document.removeEventListener('pointerdown', outside)
  document.removeEventListener('focusin', outside)
})
</script>

<template>
  <header class="header" @keydown.esc="close(); trigger?.focus()" @click="followLink">
    <div class="wrap bar">
      <NuxtLink class="brand" :to="localePath('/')" :aria-label="m.common.brandHomeAria"><AsuraLogo /> Asura</NuxtLink>
      <button
        ref="trigger"
        class="toggle"
        :aria-label="m.common.navigationAria"
        aria-controls="navigation"
        :aria-expanded="open"
        @click="open = !open"
      >
        <component :is="open ? X : Menu" :size="23" />
      </button>
      <nav id="navigation" :class="{ open }" :aria-label="m.common.mainNavAria">
        <NuxtLink :to="localePath('/workspace')">{{ m.header.workspace }}</NuxtLink>
        <NuxtLink :to="localePath('/ai')">{{ m.header.ai }}</NuxtLink>
        <NuxtLink :to="localePath('/security')">{{ m.header.security }}</NuxtLink>
        <details ref="cases">
          <summary>{{ m.header.useCases }} <ChevronDown :size="14" aria-hidden="true" /></summary>
          <div class="links">
            <NuxtLink v-for="c in useCases" :key="c.slug" :to="localePath(`/for/${c.slug}`)" class="drop-link">
              <strong>{{ c.label }}</strong>
              <span>{{ c.audience }}</span>
            </NuxtLink>
          </div>
        </details>
        <NuxtLink :to="localePath('/start')">{{ m.header.getStarted }}</NuxtLink>
      </nav>
      <LanguageSwitcher />
      <button
        type="button"
        class="theme"
        role="switch"
        :aria-label="m.common.darkModeAria"
        :aria-checked="dark"
        :title="dark ? m.common.switchToLight : m.common.switchToDark"
        @click="toggleTheme"
      >
        <Moon class="moon" :size="18" aria-hidden="true" />
        <Sun class="sun" :size="19" aria-hidden="true" />
      </button>
      <a class="github" :href="repoUrl" :aria-label="m.common.githubAria">
        <svg viewBox="0 0 16 16" width="18" height="18" fill="currentColor" aria-hidden="true">
          <path d="M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27s1.36.09 2 .27c1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.01 8.01 0 0 0 16 8c0-4.42-3.58-8-8-8Z"/>
        </svg>
        <span>{{ m.header.github }}</span>
      </a>
      <NuxtLink class="btn" :to="localePath('/start#download')">{{ m.header.download }}</NuxtLink>
    </div>
  </header>
</template>

<style scoped>
.header { position: relative; z-index: 30; background: var(--bg); border-bottom: 1px solid var(--line-soft); }
nav > a.router-link-active { color: var(--accent); }
.bar, nav, a, summary { display: flex; align-items: center; }
.bar { height: 76px; gap: 16px; font-size: 14px; font-weight: 550; }
a { gap: 5px; text-decoration: none; }
.brand { font: 620 26px/1 'Oxanium', var(--sans); letter-spacing: -.045em; gap: 10px; flex: none; }
.brand svg { width: 32px; color: var(--orange); margin-bottom: 3px; }
nav { gap: clamp(14px, 1.5vw, 21px); margin: 0 auto; white-space: nowrap; }
summary { list-style: none; cursor: pointer; gap: 6px; white-space: nowrap; }
summary::-webkit-details-marker { display: none; }
nav a:hover, summary:hover, .github:hover { color: var(--accent); }
details { position: relative; }
.links, .open {
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  box-shadow: 0 15px 35px #391b0814;
  padding: 8px;
  position: absolute;
  top: calc(100% + 12px);
  left: -14px;
  width: max-content;
  white-space: normal;
}
.drop-link {
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 2px;
  padding: 9px 14px;
  border-radius: 2px;
}
.drop-link:hover {
  background: var(--surface-2);
}
.drop-link strong {
  font-size: 14px;
  font-weight: 600;
  color: var(--text);
}
.drop-link:hover strong {
  color: var(--accent);
}
.drop-link span {
  font-size: 12px;
  font-weight: 450;
  color: var(--faint);
}
.theme {
  display: grid;
  place-items: center;
  flex: none;
  width: 36px;
  height: 36px;
  border: 0;
  background: transparent;
  border-radius: var(--radius);
}
.theme .sun, html[data-theme="dark"] .theme .moon { display: none; }
html[data-theme="dark"] .theme .sun { display: block; }
@media (hover: hover) and (pointer: fine) {
  .theme:hover { background: var(--surface-2); }
}
.github { gap: 8px; flex: none; }
.btn { padding: 8px 18px; font-size: 14px; flex: none; white-space: nowrap; }
.toggle { display: none; background: none; border: 0; padding: 6px; }
@media (max-width: 1190px) {
  .github span { display: none; }
}
@media (max-width: 1120px) {
  .bar { height: var(--compact-header-height); gap: 12px; }
  .brand { margin-right: auto; font-size: 20px; }
  .brand svg { width: 29px; }
  .toggle { display: flex; order: 1; }
  nav { display: none; }
  .btn { padding: 7px 13px; font-size: 13px; }
  nav.open { display: block; inset-inline: var(--gutter); width: auto; top: 94%; }
  nav > a, summary { padding: 10px 15px; }
  .links { width: auto; position: static; box-shadow: none; border: none; padding: 0 10px 6px; }
}
@media (max-width: 460px) {
  .bar { gap: 8px; }
  .github { display: none; }
  .brand { gap: 6px; font-size: 21px; }
  .btn { padding-inline: 10px; }
}
@media (max-width: 375px) {
  .brand { font-size: 0; gap: 0; }
  .bar { gap: 6px; }
}
</style>
