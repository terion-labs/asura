<script setup lang="ts">
import {
  Activity, Bot, Box, Cable, Database, GitBranch, Globe, History, Keyboard,
  KeyRound, Layers, LayoutGrid, Monitor, Network, PanelsTopLeft, ShieldCheck,
} from '@lucide/vue'
import { useLocalizedUseCases } from '~/content/use-cases'

definePageMeta({ key: route => route.path })
const route = useRoute()
const { m, fmt, localePath } = useI18n()
const { findUseCase } = useLocalizedUseCases()

const slug = computed(() => String(route.params.slug ?? ''))
const useCase = computed(() => findUseCase(slug.value))

if (!useCase.value) {
  throw createError({ statusCode: 404, statusMessage: m.value.common.useCaseNotFound })
}

useSitePage(
  () => useCase.value!.pageTitle,
  () => useCase.value!.description,
)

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
  cli: Bot,
}

const topics = computed(() => [
  { id: 'overview', label: m.value.useCasePage.overviewTopic, icon: LayoutGrid },
  ...useCase.value!.examples.map(({ id, label }) => ({ id, label, icon: exampleIcons[id] ?? Layers })),
])
</script>

<template>
  <main v-if="useCase">
    <PageHero
      :art="useCase.slug"
      :headline="useCase.hero.headline"
      :emphasis="useCase.hero.emphasis"
      :lede="useCase.hero.lede"
    >
      <DownloadButton />
      <NuxtLink class="btn" :to="localePath('/workspace#panels')">
        <Layers :size="15" aria-hidden="true" /> {{ m.useCasePage.exploreAllPanels }}
      </NuxtLink>
    </PageHero>

    <TopicGuide :label="useCase.label" :topics="topics">
      <section id="overview">
        <h2>{{ useCase.label }}</h2>
        <Screenshot class="visual" :file="useCase.hero.shot" :alt="useCase.hero.alt" priority />
        <table>
          <thead>
            <tr><th scope="col">{{ m.useCasePage.tableBefore }}</th><th scope="col">{{ m.useCasePage.tableAfter }}</th></tr>
          </thead>
          <tbody>
            <tr v-for="(pair, index) in useCase.comparisons" :key="index">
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
          <li v-for="(point, index) in example.points" :key="index">{{ point }}</li>
        </ul>
      </section>
    </TopicGuide>

    <UseCaseList :exclude="useCase.slug" />
    <DownloadSection />
    <FaqList :faqs="useCase.faqs" :title="fmt(m.useCasePage.faqTitle, { label: useCase.label })" />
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
