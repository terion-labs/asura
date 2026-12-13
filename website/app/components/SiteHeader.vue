<script setup lang="ts">
import { ChevronDown, Menu, Moon, Sun, X } from '@lucide/vue'
import { repoUrl } from '~/content/facts'
import { useCases } from '~/content/use-cases'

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
  meta: [{ name: 'theme-color', content: () => dark.value ? '#0b1014' : '#f3f5f5' }],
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
  if (!target.closest('.header')) close()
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
      <NuxtLink class="brand" to="/" aria-label="Asura home"><AsuraLogo /> Asura</NuxtLink>
      <button
        ref="trigger"
        class="toggle"
        aria-label="Navigation"
        aria-controls="navigation"
        :aria-expanded="open"
        @click="open = !open"
      >
        <component :is="open ? X : Menu" :size="23" />
      </button>
      <nav id="navigation" :class="{ open }" aria-label="Main">
        <NuxtLink to="/workspace">Workspace</NuxtLink>
        <details ref="cases">
          <summary>Use Cases <ChevronDown :size="14" aria-hidden="true" /></summary>
          <div class="links">
            <NuxtLink v-for="c in useCases" :key="c.slug" :to="`/for/${c.slug}`" class="drop-link">
              <strong>{{ c.label }}</strong>
              <span>{{ c.audience }}</span>
            </NuxtLink>
          </div>
        </details>
        <NuxtLink to="/ai">AI &amp; Safety</NuxtLink>
        <NuxtLink to="/start">Get Started</NuxtLink>
      </nav>
      <button
        type="button"
        class="theme"
        role="switch"
        aria-label="Dark mode"
        :aria-checked="dark"
        :title="dark ? 'Switch to light mode' : 'Switch to dark mode'"
        @click="toggleTheme"
      >
        <Moon class="moon" :size="18" aria-hidden="true" />
        <Sun class="sun" :size="19" aria-hidden="true" />
      </button>
      <a class="github" :href="repoUrl" aria-label="Asura on GitHub">
        <svg viewBox="0 0 16 16" width="18" height="18" fill="currentColor" aria-hidden="true">
          <path d="M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27s1.36.09 2 .27c1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.01 8.01 0 0 0 16 8c0-4.42-3.58-8-8-8Z"/>
        </svg>
        <span>GitHub</span>
      </a>
      <NuxtLink class="btn btn--primary" to="/start#download">Download</NuxtLink>
    </div>
  </header>
</template>

<style scoped>
.header { position: relative; z-index: 30; background: var(--bg); border-bottom: 1px solid var(--line-soft); }
nav > a.router-link-active { color: var(--accent); }
.bar, nav, a, summary { display: flex; align-items: center; }
.bar { height: 76px; gap: 28px; font-size: 14px; font-weight: 550; }
a { gap: 5px; text-decoration: none; }
.brand { font: 620 26px/1 'Oxanium', var(--sans); letter-spacing: -.045em; gap: 10px; }
.brand svg { width: 32px; color: var(--orange); margin-bottom: 3px; }
nav { gap: clamp(16px, 2.5vw, 36px); margin: 0 auto; }
summary { list-style: none; cursor: pointer; gap: 6px; }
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
  border: 1px solid var(--line);
  background: color-mix(in srgb, var(--surface) 65%, transparent);
  border-radius: var(--radius);
}
.theme .sun, html[data-theme="dark"] .theme .moon { display: none; }
html[data-theme="dark"] .theme .sun { display: block; }
@media (hover: hover) and (pointer: fine) {
  .theme:hover { border-color: var(--faint); color: var(--accent); }
}
.github { gap: 8px; }
.btn { padding: 8px 18px; font-size: 14px; }
.toggle { display: none; background: none; border: 0; padding: 6px; }
@media (max-width: 1000px) {
  .bar { height: 70px; gap: 14px; }
  .brand { margin-right: auto; font-size: 20px; }
  .brand svg { width: 29px; }
  .toggle { display: flex; order: 1; }
  .github span, nav { display: none; }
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
</style>
