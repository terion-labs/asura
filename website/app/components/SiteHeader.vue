<script setup lang="ts">
import { ArrowUpRight, ChevronDown, Menu, X } from '@lucide/vue'
import { releasesUrl, repoUrl } from '~/content/facts'
import { useCases } from '~/content/use-cases'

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
  document.addEventListener('pointerdown', outside)
  document.addEventListener('focusin', outside)
})
onBeforeUnmount(() => {
  document.removeEventListener('pointerdown', outside)
  document.removeEventListener('focusin', outside)
})
</script>

<template>
  <header class="header" @keydown.esc="close(); trigger?.focus()" @click="followLink">
    <div class="wrap bar">
      <NuxtLink class="brand" to="/" aria-label="Asura home"><AsuraLogo /> Asura</NuxtLink>
      <button ref="trigger" class="toggle" aria-label="Navigation" aria-controls="navigation" :aria-expanded="open" @click="open = !open">
        <component :is="open ? X : Menu" :size="23" />
      </button>
      <nav id="navigation" :class="{ open }" aria-label="Main">
        <NuxtLink to="/#panels">Product</NuxtLink>
        <details ref="cases">
          <summary>Use cases <ChevronDown :size="14" /></summary>
          <div class="links">
            <NuxtLink v-for="c in useCases" :key="c.slug" :to="`/for/${c.slug}`">{{ c.label }}</NuxtLink>
          </div>
        </details>
        <a :href="`${repoUrl}#getting-started`">Docs <ArrowUpRight :size="14" /></a>
        <a :href="releasesUrl">Releases <ArrowUpRight :size="14" /></a>
        <NuxtLink to="/#faq">FAQ</NuxtLink>
      </nav>
      <a class="github" :href="repoUrl" aria-label="Asura on GitHub">
          <svg viewBox="0 0 16 16" width="18" height="18" fill="currentColor" aria-hidden="true">
            <path d="M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82.64-.18 1.32-.27 2-.27s1.36.09 2 .27c1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.01 8.01 0 0 0 16 8c0-4.42-3.58-8-8-8Z"/>
          </svg>
        <span>GitHub</span>
      </a>
      <a class="btn btn--primary" href="#download">Download</a>
    </div>
  </header>
</template>

<style scoped>
.header { position: relative; z-index: 30; }
.bar, nav, a, summary { display: flex; align-items: center; }
.bar { max-width: 1296px; height: 84px; gap: 28px; font-size: 14px; font-weight: 550; }
a { gap: 5px; text-decoration: none; }
.brand { font-size: 26px; font-weight: 750; letter-spacing: -.055em; gap: 9px; }
.brand svg { width: 34px; color: #ed4d14; }
nav { gap: clamp(16px,2.5vw,36px); margin: 0 auto; }
summary { list-style: none; cursor: pointer; gap: 6px; }
summary::-webkit-details-marker { display: none; }
nav a:hover, summary:hover, .github:hover { color: var(--accent); }
details { position: relative; }
.links, .open {
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: 12px;
  box-shadow: 0 15px 35px #391b0814;
  padding: 8px;
  position: absolute;
  top: calc(100% + 12px);
  left: -14px;
  width: max-content;
}
.links a { padding: 9px 12px; }
.github { gap: 8px; }
.btn { padding: 8px 18px; font-size: 14px; }
.toggle { display: none; background: none; border: 0; padding: 6px; }
@media (max-width: 860px) {
  .bar { height: 70px; gap: 14px; padding-inline: 18px; }
  .brand { margin-right: auto; font-size: 23px; }
  .brand svg { width: 29px; }
  .toggle { display: flex; order: 1; }
  .github span, nav { display: none; }
  .btn { padding: 7px 13px; font-size: 13px; }
  nav.open { display: block; left: 4%; width: 92%; top: 94%; }
  nav a, summary { padding: 10px 15px; }
  .links { position: static; box-shadow: none; border: none; padding: 0 14px; }
}
</style>
