<script setup lang="ts">
import { ArrowRight, Check, Layers, X } from '@lucide/vue'
import { findUseCase, useCases } from '~/content/use-cases'

definePageMeta({ key: route => route.path })
const route = useRoute()
const slug = String(route.params.slug ?? '')
const useCase = findUseCase(slug)

if (!useCase) {
  throw createError({ statusCode: 404, statusMessage: 'Use case not found' })
}

useSitePage(useCase.pageTitle, useCase.description)

const base = useRuntimeConfig().app.baseURL
const otherUseCases = useCases.filter(item => item.slug !== useCase.slug)
</script>

<template>
  <main>
    <!-- Ad-ready Hero -->
    <section class="uc-hero">
      <div class="wrap">
        <div class="uc-hero__head">
          <p class="eyebrow">{{ useCase.hero.eyebrow }}</p>
          <h1>
            {{ useCase.hero.headline }}<br />
            <em>{{ useCase.hero.emphasis }}</em>
          </h1>
          <p class="section-lede">{{ useCase.hero.lede }}</p>
          <div class="uc-hero__ctas">
            <DownloadButton />
            <NuxtLink class="btn" to="/workspace">
              <Layers :size="15" aria-hidden="true" /> Explore all 10 panels
            </NuxtLink>
          </div>
          <p class="uc-hero__meta">
            Open source (AGPL-3.0) · Early alpha · macOS (Apple silicon) &amp; Linux · No server agents
          </p>
        </div>

        <a
          class="shot uc-hero__shot"
          :href="`${base}shots/${useCase.hero.shot}`"
          target="_blank"
          rel="noopener"
          :aria-label="`Open full-size screenshot: ${useCase.label}`"
        >
          <img
            :src="`${base}shots/${useCase.hero.shot}`"
            :alt="useCase.hero.alt"
            width="1760"
            height="1100"
            fetchpriority="high"
          />
        </a>
      </div>
    </section>

    <!-- Before vs With Asura -->
    <section class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">Why switch</p>
        <h2 class="section-title">What changes on day one.</h2>
        <div class="compare-grid">
          <article v-for="(pair, i) in useCase.comparisons" :key="i" class="compare-card">
            <div class="compare-row compare-row--before">
              <span class="compare-badge"><X :size="14" aria-hidden="true" /> Before</span>
              <p>{{ pair.before }}</p>
            </div>
            <div class="compare-row compare-row--after">
              <span class="compare-badge compare-badge--ok"><Check :size="14" aria-hidden="true" /> With Asura</span>
              <p>{{ pair.after }}</p>
            </div>
          </article>
        </div>
      </div>
    </section>

    <!-- Concrete real-world usage examples -->
    <section
      v-for="(example, idx) in useCase.examples"
      :key="example.title"
      :class="['section', { 'section--alt': idx % 2 === 1 }]"
    >
      <div :class="['wrap', 'example', { 'example--flip': idx % 2 === 1 }]">
        <div class="example__copy">
          <p class="eyebrow">{{ example.tag }}</p>
          <h2 class="section-title example__title">{{ example.title }}</h2>
          <p class="section-lede">{{ example.scenario }}</p>
          <ul class="example__points">
            <li v-for="point in example.points" :key="point">{{ point }}</li>
          </ul>
        </div>
        <a
          class="shot example__shot"
          :href="`${base}shots/${example.shot}`"
          target="_blank"
          rel="noopener"
        >
          <img
            :src="`${base}shots/${example.shot}`"
            :alt="example.alt"
            width="1760"
            height="1100"
          />
        </a>
      </div>
    </section>

    <DownloadSection heading-tag="h2" />

    <FaqList :faqs="useCase.faqs" :title="`${useCase.label} FAQ`" />

    <!-- Explore other use cases -->
    <section class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">More ways engineers use Asura</p>
        <h2 class="section-title">Explore other use cases.</h2>
        <div class="other-grid">
          <NuxtLink
            v-for="item in otherUseCases"
            :key="item.slug"
            :to="`/for/${item.slug}`"
            class="other-card"
          >
            <span class="other-card__aud">{{ item.audience }}</span>
            <h3>{{ item.label }}</h3>
            <p>{{ item.summary }}</p>
            <span class="other-card__go">See examples <ArrowRight :size="15" aria-hidden="true" /></span>
          </NuxtLink>
        </div>
      </div>
    </section>
  </main>
</template>

<style scoped>
.uc-hero {
  padding: clamp(44px, 5vw, 76px) 0 88px;
}

.uc-hero__head {
  max-width: 920px;
}

.uc-hero h1 {
  font-size: clamp(42px, 5.4vw, 82px);
  line-height: 1;
  font-weight: 490;
  letter-spacing: -0.04em;
}

.uc-hero h1 em {
  font-weight: 410;
}

.uc-hero__ctas {
  display: flex;
  flex-wrap: wrap;
  gap: 12px;
  margin-top: 28px;
}

.uc-hero__meta {
  margin-top: 14px;
  font-size: 13px;
  color: var(--faint);
}

.uc-hero__shot {
  display: block;
  margin-top: 44px;
  cursor: zoom-in;
}

/* Before / After */
.compare-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 20px;
  margin-top: 38px;
}

.compare-card {
  background: var(--surface);
  border: 1px solid var(--line-soft);
  border-radius: var(--radius);
  overflow: hidden;
  display: flex;
  flex-direction: column;
}

.compare-row {
  padding: 22px 24px;
  flex: 1;
}

.compare-row--before {
  background: color-mix(in srgb, var(--surface) 45%, var(--bg-alt));
  border-bottom: 1px solid var(--line-soft);
}

.compare-row--before p {
  color: var(--faint);
  font-size: 14.5px;
  line-height: 1.55;
}

.compare-row--after p {
  color: var(--text);
  font-size: 15px;
  font-weight: 500;
  line-height: 1.55;
}

.compare-badge {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-family: var(--mono);
  font-size: 11px;
  text-transform: uppercase;
  letter-spacing: 0.08em;
  color: var(--faint);
  margin-bottom: 10px;
}

.compare-badge--ok {
  color: var(--accent);
}

/* Examples */
.example {
  display: grid;
  grid-template-columns: minmax(0, 44%) minmax(0, 1fr);
  gap: 6%;
  align-items: center;
}

.example--flip .example__copy {
  order: 2;
}

.example--flip .example__shot {
  order: 1;
}

.example__title {
  font-size: clamp(30px, 3.3vw, 46px);
}

.example__points {
  margin: 24px 0 0;
  padding: 0;
  list-style: none;
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.example__points li {
  color: var(--muted);
  font-size: 15px;
  line-height: 1.55;
  padding-left: 16px;
  border-left: 2px solid var(--line);
}

.example__shot {
  display: block;
  cursor: zoom-in;
}

/* Other use cases */
.other-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 18px;
  margin-top: 36px;
}

.other-card {
  background: var(--surface);
  border: 1px solid var(--line-soft);
  border-radius: var(--radius);
  padding: 24px 26px;
  text-decoration: none;
  display: flex;
  flex-direction: column;
  gap: 8px;
  transition: border-color 0.15s ease, transform 0.15s ease;
}

.other-card:hover {
  border-color: var(--accent);
  transform: translateY(-2px);
}

.other-card__aud {
  font-family: var(--mono);
  font-size: 11.5px;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--accent);
}

.other-card h3 {
  font-size: 21px;
}

.other-card p {
  color: var(--muted);
  font-size: 14.5px;
  line-height: 1.55;
}

.other-card__go {
  margin-top: auto;
  padding-top: 10px;
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 14px;
  font-weight: 600;
  color: var(--text);
}

.other-card:hover .other-card__go {
  color: var(--accent);
}

@media (max-width: 960px) {
  .compare-grid,
  .example,
  .other-grid {
    grid-template-columns: minmax(0, 1fr);
    gap: 24px;
  }

  .example--flip .example__copy,
  .example--flip .example__shot {
    order: initial;
  }
}
</style>
