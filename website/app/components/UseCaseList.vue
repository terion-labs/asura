<script setup lang="ts">
import { ArrowUpRight } from '@lucide/vue'
import { useCases } from '~/content/use-cases'

defineProps<{ exclude?: string }>()
</script>

<template>
  <section id="use-cases" class="section">
    <div class="wrap">
      <h2 class="section-title">{{ exclude ? 'Explore other use cases.' : 'Real-world setups you can switch to today.' }}</h2>
      <p v-if="!exclude" class="section-lede">
        Whether you manage Linux servers over SSH, run Kubernetes clusters, juggle client VPNs, or
        build full-stack apps locally — see how Asura fits your day-to-day work.
      </p>

      <div class="uc-grid">
        <NuxtLink
          v-for="uc in useCases.filter(item => item.slug !== exclude)"
          :key="uc.slug"
          :to="`/for/${uc.slug}`"
          class="uc-card"
        >
          <ArrowUpRight :size="18" aria-hidden="true" />
          <h3>{{ uc.label }}</h3>
          <p class="uc-card__summary">{{ uc.summary }}</p>
        </NuxtLink>
      </div>
    </div>
  </section>
</template>

<style scoped>
/* Real-world use cases */
.uc-grid {
  border-bottom: 1px solid var(--line);
  margin-top: 40px;
}

.uc-card {
  display: grid;
  grid-template-columns: minmax(max-content, 28%) 1fr 22px;
  grid-template-areas: 'title summary arrow';
  align-items: center;
  gap: 8px 5%;
  padding: 28px var(--gutter);
  border-top: 1px solid var(--line);
  text-decoration: none;
  transition: background-color .16s ease;
}

.uc-card:is(:hover, :focus-visible) { background: var(--accent-soft); }
.uc-card svg {
  grid-area: arrow;
  color: var(--faint);
  justify-self: center;
  transition: transform .16s ease;
}

.uc-card:hover svg { transform: translate(2px, -2px); }

.uc-card h3 {
  grid-area: title;
  font-size: 23px;
  letter-spacing: -.025em;
}

.uc-card__summary {
  grid-area: summary;
  color: var(--muted);
  font-size: 15.5px;
}

@media (max-width: 960px) {
  .uc-card {
    grid-template-columns: 1fr 22px;
    grid-template-areas: 'title arrow' 'summary summary';
  }
}
</style>
