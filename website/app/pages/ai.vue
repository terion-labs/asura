<script setup lang="ts">
import { ArrowRight, ArrowUpRight, Bot, Hand, KeyRound, LockKeyhole, Network, SlidersHorizontal, Terminal } from '@lucide/vue'
import { repoUrl } from '~/content/facts'

const { m, fmt, localePath, localizedFacts } = useI18n()

useSitePage(
  () => m.value.ai.metaTitle,
  () => m.value.ai.metaDescription,
)

const agentIcons = [Terminal, LockKeyhole, Hand, KeyRound] as const
const agentRows = computed(() =>
  m.value.ai.agentRows.map((row, i) => ({
    icon: agentIcons[i]!,
    title: row.title,
    body: row.body,
  })),
)

const topics = computed(() => [
  { id: 'agent', label: m.value.ai.topics.agent, icon: Bot },
  { id: 'permissions', label: m.value.ai.topics.permissions, icon: SlidersHorizontal },
  { id: 'data', label: m.value.ai.topics.data, icon: Network },
])
</script>

<template>
  <main>
    <PageHero
      art="ai"
      :headline="m.ai.heroHeadline"
      :emphasis="m.ai.heroEmphasis"
      :lede="m.ai.heroLede"
    >
      <a class="btn" href="#permissions">{{ m.ai.heroCta }} <ArrowRight :size="17" aria-hidden="true" /></a>
    </PageHero>

    <TopicGuide :label="m.ai.topicsAria" :topics="topics">
      <section id="agent">
        <h2>{{ m.ai.agentTitle }}</h2>
        <p>{{ m.ai.agentLede }}</p>
        <figure>
          <Screenshot
            file="workspace-kubernetes-agent.webp"
            :alt="m.ai.agentShotAlt"
          />
          <figcaption>{{ m.ai.agentShotCaption }}</figcaption>
        </figure>
        <div class="rows">
          <div v-for="(row, index) in agentRows" :key="index">
            <component :is="row.icon" aria-hidden="true" />
            <h3>{{ row.title }}</h3>
            <p><RichText :text="row.body" /></p>
          </div>
        </div>
      </section>

      <section id="permissions">
        <h2>{{ m.ai.permissionsTitle }}</h2>
        <p>{{ m.ai.permissionsLede }}</p>
        <div class="rows">
          <article v-for="(item, index) in m.ai.permissions" :key="index">
            <h3>{{ item.level }} <span>{{ item.badge }}</span></h3>
            <p>{{ item.text }}</p>
          </article>
        </div>
      </section>

      <section id="data">
        <h2>{{ m.ai.dataTitle }}</h2>
        <p>{{ m.ai.dataLede }}</p>
        <div class="rows">
          <div>
            <h3>{{ m.ai.dataLocalTitle }}</h3>
            <p>
              <RichText
                :text="m.ai.dataLocalBody"
                :links="{ credentials: localePath('/security#credentials') }"
              />
            </p>
          </div>
          <div>
            <h3>{{ m.ai.dataModelTitle }}</h3>
            <p>{{ m.ai.dataModelBody }}</p>
            <p class="provider-list">
              <RichText :text="fmt(m.ai.dataSupportedNow, { providers: localizedFacts.providers.join(' · ') })" /><br />
              <span>{{ fmt(m.ai.dataComingSoon, { providersComingSoon: localizedFacts.providersComingSoon.join(', ') }) }}</span>
            </p>
          </div>
          <div>
            <h3>{{ m.ai.dataMcpTitle }}</h3>
            <p>{{ m.ai.dataMcpBody }}</p>
            <a class="more" :href="`${repoUrl}/blob/main/docs/agent-tool-sequences-and-mcp.md`">
              {{ m.ai.dataMcpLink }} <ArrowUpRight :size="17" aria-hidden="true" />
            </a>
          </div>
        </div>
      </section>
    </TopicGuide>
  </main>
</template>

<style scoped>
#agent .rows svg {
  float: left;
  width: 20px;
  margin-right: 10px;
  margin-top: 2px;
  color: var(--accent);
}
figure { margin: 28px 0 0; }
figcaption { font-size: 14px; color: var(--faint); margin-top: 12px; }
article h3 { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
article span { font: 13px var(--mono); color: var(--faint); }

.provider-list {
  margin-top: 12px;
  font-size: 14px;
  color: var(--muted);
}

.provider-list span {
  color: var(--faint);
}
</style>
