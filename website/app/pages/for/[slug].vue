<script setup lang="ts">
import {
  Activity, Box, Cable, Database, GitBranch, Globe, History, Keyboard,
  KeyRound, Layers, LayoutGrid, Monitor, Network, PanelsTopLeft, ShieldCheck,
} from '@lucide/vue'
import { findUseCase } from '~/content/use-cases'

definePageMeta({ key: route => route.path })
const route = useRoute()
const slug = String(route.params.slug ?? '')
const useCase = findUseCase(slug)

if (!useCase) {
  throw createError({ statusCode: 404, statusMessage: 'Use case not found' })
}

useSitePage(useCase.pageTitle, useCase.description)

const exampleIcons: Record<string, typeof Layers> = {
  localhost: Globe,
  continuity: History,
  processes: Activity,
  helm: Layers,
  docker: Box,
  approval: ShieldCheck,
  vpn: Cable,
  isolation: Monitor,
  switching: PanelsTopLeft,
  sql: Database,
  redis: KeyRound,
  git: GitBranch,
  takeover: Keyboard,
  models: Network,
}
const topics = [
  { id: 'overview', label: 'Overview', icon: LayoutGrid },
  ...useCase.examples.map(({ id, label }) => ({ id, label, icon: exampleIcons[id] ?? Layers })),
]
</script>

<template>
  <main>
    <PageHero
      :art="useCase.slug"
      :headline="useCase.hero.headline"
      :emphasis="useCase.hero.emphasis"
      :lede="useCase.hero.lede"
    >
      <DownloadButton />
      <NuxtLink class="btn" to="/workspace#panels">
        <Layers :size="15" aria-hidden="true" /> Explore all 10 panels
      </NuxtLink>
    </PageHero>

    <TopicGuide :label="useCase.label" :topics="topics">
      <section id="overview">
        <h2>{{ useCase.label }}</h2>
        <Screenshot class="visual" :file="useCase.hero.shot" :alt="useCase.hero.alt" priority />
        <table>
          <thead>
            <tr><th scope="col">Before</th><th scope="col">With Asura</th></tr>
          </thead>
          <tbody>
            <tr v-for="pair in useCase.comparisons" :key="pair.before">
              <td>{{ pair.before }}</td>
              <td>{{ pair.after }}</td>
            </tr>
          </tbody>
        </table>
      </section>

      <section v-for="example in useCase.examples" :id="example.id" :key="example.id">
        <h2>{{ example.title }}</h2>
        <p>{{ example.scenario }}</p>
        <SessionContinuity v-if="'animation' in example" class="visual" />
        <Screenshot v-else class="visual" :file="example.shot" :alt="example.alt" />
        <ul>
          <li v-for="point in example.points" :key="point">{{ point }}</li>
        </ul>
      </section>
    </TopicGuide>

    <UseCaseList :exclude="useCase.slug" />
    <DownloadSection />
    <FaqList :faqs="useCase.faqs" :title="`${useCase.label} FAQ`" />
  </main>
</template>

<style scoped>
.visual { margin-top: 28px; }
table {
  width: 100%;
  table-layout: fixed;
  border-collapse: collapse;
  overflow-wrap: anywhere;
  margin-top: 28px;
  text-align: left;
  font-size: 15px;
}
th, td { padding-block: 16px; vertical-align: top; }
th { font-size: 18px; }
td { border-top: 1px solid var(--line-soft); }
tr > :first-child { color: var(--muted); padding-right: clamp(14px, 3vw, 36px); }
ul { margin: 28px 0 0; padding-left: 20px; color: var(--muted); }
li { padding-left: 6px; }
li + li { margin-top: 12px; }
li::marker { color: var(--orange); }
</style>
