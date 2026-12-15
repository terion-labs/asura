<script setup lang="ts">
import type { Component } from 'vue'

const props = defineProps<{
  label: string
  topics: { id: string; label: string; icon: Component }[]
}>()

const current = ref(props.topics[0]?.id)
const content = ref<HTMLElement>()
onMounted(() => {
  const sections = Array.from(content.value!.querySelectorAll(':scope > section[id]'))
  function trackSection() {
    const active = sections.findLast(section => section.getBoundingClientRect().top <= window.innerHeight * .3)
    current.value = active?.id ?? props.topics[0]?.id
  }
  trackSection()
  window.addEventListener('scroll', trackSection, { passive: true })
  window.addEventListener('resize', trackSection)
  onBeforeUnmount(() => {
    window.removeEventListener('scroll', trackSection)
    window.removeEventListener('resize', trackSection)
  })
})
</script>

<template>
  <div class="wrap guide">
    <nav :aria-label="label">
      <a
        v-for="topic in topics"
        :key="topic.id"
        :href="`#${topic.id}`"
        :aria-current="current === topic.id ? 'location' : undefined"
      >
        <component :is="topic.icon" :size="17" aria-hidden="true" />
        {{ topic.label }}
      </a>
    </nav>

    <div ref="content" class="topics"><slot /></div>
  </div>
</template>

<style scoped>
.guide {
  overflow-wrap: anywhere;
  display: grid;
  grid-template-columns: 23% minmax(0, 1fr);
  gap: 7%;
  align-items: start;
  padding-block: clamp(48px, 6vw, 88px);
}
nav { position: sticky; top: 40px; }
nav a {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 11px 16px;
  border-left: 2px solid var(--line-soft);
  text-decoration: none;
  color: var(--muted);
  font-size: 15px;
  font-weight: 550;
}
nav svg { flex: none; }
nav a:hover { background: var(--bg-alt); }
nav a[aria-current] { border-color: var(--orange); color: var(--text); background: var(--bg-alt); }
.topics :deep(> section) { scroll-margin-top: 40px; }
.topics :deep(> section + section) {
  margin-top: 72px;
  padding-top: 72px;
  border-top: 1px solid var(--line-soft);
}
.topics :deep(> section > h2) {
  font-size: clamp(30px, 3vw, 42px);
  letter-spacing: -.045em;
  text-wrap: balance;
  line-height: 1.08;
}
.topics :deep(> section > p) {
  margin-top: 18px;
  color: var(--muted);
  text-wrap: pretty;
  max-width: 75ch;
  font-size: 16.5px;
}
.topics :deep(.rows) { margin-top: 32px; }
.topics :deep(.rows h3) { margin-bottom: 8px; font-size: 20px; }
.topics :deep(.rows p) { color: var(--muted); }
@media (max-width: 980px) {
  .guide { grid-template-columns: minmax(0,1fr); gap: 44px; }
  nav { position: static; display: grid; grid-template-columns: repeat(3,1fr); gap: 6px; }
  nav a, nav a[aria-current] { border: 0; background: none; padding: 6px 0; color: var(--text); }
  nav a:hover { text-decoration: underline; }
}
@media (max-width: 720px) {
  nav { grid-template-columns: repeat(2, 1fr); }
  nav a { font-size: 14px; gap: 8px; }
  .topics :deep(> section + section) { margin-top: 44px; padding-top: 44px; }
  .topics :deep(> section > p) { font-size: 16px; }
}
</style>
