<script setup lang="ts">
defineProps<{
  art: string
  headline: string
  emphasis: string
  lede: string
}>()

const base = useRuntimeConfig().app.baseURL
</script>

<template>
  <div
    class="wrap page-title"
    :style="{
      '--light-art': `url(${base}prism/${art}-light.webp)`,
      '--dark-art': `url(${base}prism/${art}-dark.webp)`,
    }"
  >
    <h1>{{ headline }}<br /><em>{{ emphasis }}</em></h1>
    <p class="section-lede">{{ lede }}</p>
    <div class="actions"><slot /></div>
  </div>
</template>

<style scoped>
.page-title {
  position: relative;
  isolation: isolate;
  padding-block: clamp(56px, 7vw, 112px);
  border-bottom: 1px solid var(--line-soft);
}
.page-title::before {
  content: '';
  position: absolute;
  z-index: -1;
  inset: 0 0 0 40%;
  background: var(--light-art) 62% center / cover no-repeat;
  mask-image: linear-gradient(105deg, transparent 17%, black 82%);
  pointer-events: none;
}
html[data-theme="dark"] .page-title::before { background-image: var(--dark-art); }
h1 {
  font-size: clamp(38px, 5.4vw, 76px);
  line-height: .99;
  text-wrap: balance;
}
.section-lede {
  font-size: clamp(17px, 1.6vw, 20px);
  max-width: min(48ch, 58%);
  text-wrap: pretty;
}
.actions { display: flex; align-items: center; flex-wrap: wrap; margin-top: 28px; gap: 12px; }

@media (max-width: 720px) {
  h1 { font-size: clamp(30px, 8.8vw, 44px); }
  .section-lede { max-width: 39ch; }
  .page-title::before {
    left: 0;
    background-position: 50% 40%;
    mask-image: linear-gradient(115deg, transparent 50%, #0002 76%, #0008);
  }
}
</style>
