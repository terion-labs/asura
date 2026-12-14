<script setup lang="ts">
import { ArrowRight, Cable, History, Layers, List, LockKeyhole } from '@lucide/vue'

const { m, fmt, localePath, localizedFacts } = useI18n()

useSitePage(
  () => m.value.workspace.metaTitle,
  () => m.value.workspace.metaDescription,
)

const boundaryShots = [
  'workspace-browser-remote',
  'settings-workspace-editor-networking',
  'settings-workspace-editor-isolated',
] as const

const boundaries = computed(() =>
  m.value.workspace.boundaries.map((item, i) => ({
    shot: boundaryShots[i]!,
    title: item.title,
    alt: item.alt,
    text: item.text,
  })),
)

const topics = computed(() => [
  { id: 'panels', label: m.value.workspace.topics.panels, icon: Layers },
  { id: 'continuity', label: m.value.workspace.topics.continuity, icon: History },
  { id: 'isolation', label: m.value.workspace.topics.isolation, icon: Cable },
  { id: 'security', label: m.value.workspace.topics.security, icon: LockKeyhole },
  { id: 'stack', label: m.value.workspace.topics.stack, icon: List },
])
</script>

<template>
  <main>
    <PageHero
      art="workspace"
      :headline="m.workspace.heroHeadline"
      :emphasis="m.workspace.heroEmphasis"
      :lede="m.workspace.heroLede"
    >
      <a class="btn" href="#panels">{{ m.workspace.heroCta }} <ArrowRight :size="17" aria-hidden="true" /></a>
    </PageHero>

    <TopicGuide :label="m.workspace.topicsAria" :topics="topics">
      <section id="panels">
        <h2>{{ m.workspace.panelsTitle }}</h2>
        <p>{{ m.workspace.panelsLede }}</p>
        <PanelTour />
      </section>

      <section id="continuity">
        <h2>{{ m.workspace.continuityTitle }}</h2>
        <p>{{ m.workspace.continuityLede }}</p>
        <SessionContinuity class="demo" />
        <div class="rows">
          <div v-for="(row, index) in m.workspace.continuityRows" :key="index">
            <h3>{{ row.title }}</h3>
            <p><RichText :text="row.body" /></p>
          </div>
        </div>
        <figure>
          <Screenshot
            file="settings-workspaces.webp"
            :alt="m.workspace.continuityShotAlt"
          />
          <figcaption>{{ m.workspace.continuityShotCaption }}</figcaption>
        </figure>
      </section>

      <section id="isolation">
        <h2>{{ m.workspace.isolationTitle }}</h2>
        <p>{{ m.workspace.isolationLede }}</p>
        <div class="rows">
          <article v-for="item in boundaries" :key="item.shot">
            <div>
              <h3>{{ item.title }}</h3>
              <p>{{ item.text }}</p>
            </div>
            <Screenshot :file="`${item.shot}.webp`" :alt="item.alt" />
          </article>
        </div>
      </section>

      <section id="security">
        <h2>{{ m.workspace.securityTitle }}</h2>
        <p>{{ m.workspace.securityBody }}</p>
        <NuxtLink class="more" :to="localePath('/security')">
          {{ m.workspace.securityMore }} <ArrowRight :size="17" aria-hidden="true" />
        </NuxtLink>
      </section>

      <section id="stack">
        <h2>{{ m.workspace.stackTitle }}</h2>
        <div class="rows">
          <div>
            <h3>{{ m.workspace.stackDatabasesTitle }}</h3>
            <p>{{ fmt(m.workspace.stackDatabasesBody, { databases: localizedFacts.databases.join(', ') }) }}</p>
          </div>
          <div>
            <h3>{{ m.workspace.stackFilesTitle }}</h3>
            <p>{{ fmt(m.workspace.stackFilesBody, { fileProviders: localizedFacts.fileProviders.join(', ') }) }}</p>
          </div>
          <div>
            <h3>{{ m.workspace.stackNetworkTitle }}</h3>
            <p>{{ fmt(m.workspace.stackNetworkBody, { networkRoutes: localizedFacts.networkRoutes.join(', ') }) }}</p>
          </div>
          <div>
            <h3>{{ m.workspace.stackPlatformsTitle }}</h3>
            <p>
              <RichText :text="fmt(m.workspace.stackMacos, { shipped: localizedFacts.platforms.shipped })" /><br />
              <RichText :text="fmt(m.workspace.stackLinux, { linux: localizedFacts.platforms.linux })" /><br />
              <RichText :text="fmt(m.workspace.stackWindows, { upcoming: localizedFacts.platforms.upcoming })" />
            </p>
            <NuxtLink class="more" :to="localePath('/start#download')">
              {{ m.workspace.stackDownloadMore }} <ArrowRight :size="17" aria-hidden="true" />
            </NuxtLink>
          </div>
        </div>
      </section>
    </TopicGuide>
  </main>
</template>

<style scoped>
.tour, .demo, figure { margin: 30px 0 0; }
#security .more { margin-top: 16px; }
figcaption { margin-top: 12px; font-size: 14px; color: var(--faint); }
article {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 28px;
  align-items: center;
}
@media (max-width: 680px) {
  article { grid-template-columns: minmax(0, 1fr); gap: 18px; }
}
</style>
