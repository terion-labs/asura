<script setup lang="ts">
import { ArrowRight, CheckCircle2, Maximize2 } from '@lucide/vue'
import { workflows } from '~/content/workflows'

definePageMeta({ key: route => route.path })
const route = useRoute()
const index = workflows.findIndex(item => item.slug === route.params.slug)
const guide = workflows[index]
if (!guide) throw createError({ statusCode: 404, statusMessage: 'Workflow not found' })

useSitePage(guide.title, guide.problem)
const base = useRuntimeConfig().app.baseURL
const selected = ref(0)
const step = computed(() => guide.steps[selected.value]!)
const image = computed(() => `${base}shots/${step.value.shot}.webp`)
const next = workflows[(index + 1) % workflows.length]!

async function showStep(i: number, event: MouseEvent) {
  const button = event.currentTarget as HTMLButtonElement
  selected.value = i
  await nextTick()
  if (button.getBoundingClientRect().top < 0) button.scrollIntoView({ block: 'start' })
}
</script>

<template>
  <main class="wrap guide">
    <NuxtLink class="eyebrow" to="/#workflows">← Workflows / 0{{ index + 1 }}</NuxtLink>
    <div class="intro">
      <h1>{{ guide.title }}.</h1>
      <p class="section-lede">{{ guide.problem }}</p>
    </div>
    <div class="prerequisite"><strong>Before you start</strong> {{ guide.needs }}</div>
    <div class="walk">
      <div class="steps">
        <p class="eyebrow">{{ guide.tools }}</p>
        <div v-for="(item, i) in guide.steps" :key="item.action">
          <button :aria-expanded="i === selected" :aria-controls="`detail-${i}`" @click="showStep(i, $event)">
            <span>0{{ i + 1 }}</span> {{ item.action }}
          </button>
          <div v-show="i === selected" :id="`detail-${i}`" class="detail">
            <p>{{ item.detail }}</p>
            <a class="mobile-shot shot" :href="image"><img :src="image" :alt="item.caption" width="1760" height="1100" /></a>
          </div>
        </div>
      </div>
      <figure aria-live="polite">
        <a class="shot" :href="image"><img :src="image" :alt="step.caption" width="1760" height="1100" /></a>
        <figcaption>{{ step.caption }} <a :href="image" aria-label="Open full screenshot"><Maximize2 :size="17" /></a></figcaption>
      </figure>
    </div>
    <div class="outcome">
      <CheckCircle2 :size="32" />
      <div>
        <h2>{{ guide.outcome }}</h2>
        <p>{{ guide.tip }}</p>
      </div>
    </div>
    <div class="follow">
      <NuxtLink class="btn btn--primary" to="/start">Set up Asura <ArrowRight :size="16" /></NuxtLink>
      <NuxtLink class="more" :to="`/workflows/${next.slug}`">{{ next.title }} <ArrowRight :size="17" /></NuxtLink>
    </div>
  </main>
</template>

<style scoped>
.guide { padding-block: 64px 86px; }
.eyebrow { text-decoration: none; }
.intro, .walk { display: grid; gap: 5%; grid-template-columns: 1fr 1fr; align-items: center; }
h1 { margin-top: 24px; font-size: clamp(52px, 5.7vw, 84px); }
.prerequisite { margin: 42px 0 58px; padding: 18px 0; border-block: 1px solid var(--line); color: var(--muted); font-size: 15px; }
strong { margin-right: 18px; color: var(--text); }
.walk { grid-template-columns: 36% 59%; align-items: start; }
.steps > div { border-top: 1px solid var(--line); }
button { background: none; border: 0; padding: 19px 0; display: flex; gap: 16px; width: 100%; font-size: 18px; font-weight: 600; text-align: left; align-items: baseline; line-height: 1.35; }
button[aria-expanded=true], button:hover { color: var(--accent); }
button span { font: 13px var(--mono); }
.detail { margin: 0 0 24px 32px; color: var(--muted); }
figure { margin: 0; }
.shot { display: block; cursor: zoom-in; }
.mobile-shot { display: none; }
figcaption, .follow { display: flex; justify-content: space-between; gap: 24px; align-items: center; }
figcaption { font-size: 14px; margin-top: 18px; color: var(--muted); }
.outcome { display: flex; gap: 20px; padding: 38px; margin: 62px 0 28px; background: var(--bg-alt); }
.outcome svg { flex: none; color: var(--accent); }
.outcome p { margin-top: 10px; color: var(--muted); }
@media (max-width: 800px) {
  .guide { padding-block: 30px 56px; }
  .intro, .walk { display: block; }
  .prerequisite { margin: 24px 0 36px; }
  strong { display: block; }
  figure { display: none; }
  .mobile-shot { display: block; margin: 20px 0 0 -32px; }
  .outcome { padding: 20px; margin-top: 30px; flex-direction: column; }
  .follow { flex-wrap: wrap; }
}
</style>
