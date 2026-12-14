<script setup lang="ts">
import {
  ArrowRight, ArrowUpRight, Bot, Cable, Database, KeyRound, Laptop,
  Network, PanelsTopLeft, SquareTerminal, Ticket, Vault,
} from '@lucide/vue'
import { repoUrl } from '~/content/facts'

const { m, localePath } = useI18n()

useSitePage(
  () => m.value.security.metaTitle,
  () => m.value.security.metaDescription,
)

const source = `${repoUrl}/blob/main`
const topics = computed(() => [
  { id: 'device', label: m.value.security.topics.device, icon: Laptop },
  { id: 'credentials', label: m.value.security.topics.credentials, icon: KeyRound },
  { id: 'isolation', label: m.value.security.topics.isolation, icon: PanelsTopLeft },
  { id: 'vpn', label: m.value.security.topics.vpn, icon: Cable },
  { id: 'agent', label: m.value.security.topics.agent, icon: Bot },
  { id: 'data', label: m.value.security.topics.data, icon: Network },
])

const flowIcons = [Database, Ticket, Vault, SquareTerminal] as const
</script>

<template>
  <main>
    <PageHero
      art="security"
      :headline="m.security.heroHeadline"
      :emphasis="m.security.heroEmphasis"
      :lede="m.security.heroLede"
    >
      <a class="btn" :href="`${source}/src/Asura.Infrastructure/ApplicationEncryptionRuntime.cs`">
        {{ m.security.heroCta }} <ArrowUpRight :size="17" aria-hidden="true" />
      </a>
    </PageHero>

    <TopicGuide :label="m.security.topicsAria" :topics="topics">
      <section id="device">
        <h2>{{ m.security.deviceTitle }}</h2>
        <p>{{ m.security.deviceP1 }}</p>
        <p><RichText :text="m.security.deviceP2" /></p>
        <figure>
          <Screenshot
            file="settings-secrets.webp"
            :alt="m.security.deviceShotAlt"
          />
          <figcaption>{{ m.security.deviceShotCaption }}</figcaption>
        </figure>
        <details>
          <summary>{{ m.security.pinSummary }}</summary>
          <p>{{ m.security.pinP1 }}</p>
          <p>{{ m.security.pinP2 }}</p>
          <a class="more" :href="`${source}/src/Asura.Infrastructure/StartupProtectionRuntime.cs`">
            {{ m.security.pinLink }} <ArrowUpRight :size="16" aria-hidden="true" />
          </a>
        </details>
        <details>
          <summary>{{ m.security.clipboardSummary }}</summary>
          <p>{{ m.security.clipboardP1 }}</p>
          <p>{{ m.security.clipboardP2 }}</p>
        </details>
      </section>

      <section id="credentials">
        <h2>{{ m.security.credentialsTitle }}</h2>
        <p>{{ m.security.credentialsP1 }}</p>
        <h3>{{ m.security.credentialsFlowTitle }}</h3>
        <ol class="flow">
          <li v-for="(step, index) in m.security.credentialsFlow" :key="index">
            <component :is="flowIcons[index]" aria-hidden="true" />
            <strong>{{ step.title }}</strong>
            {{ step.body }}
          </li>
        </ol>
        <p>{{ m.security.credentialsP2 }}</p>
        <p><RichText :text="m.security.credentialsP3" /></p>
        <a class="more" :href="`${source}/docs/adr/0014-lifetime-bound-connection-credential-broker.md`">
          {{ m.security.credentialsLink }} <ArrowUpRight :size="16" aria-hidden="true" />
        </a>
      </section>

      <section id="isolation">
        <h2>{{ m.security.isolationTitle }}</h2>
        <p>{{ m.security.isolationP1 }}</p>
        <p>{{ m.security.isolationP2 }}</p>
        <figure>
          <Screenshot
            file="settings-workspace-editor-isolated.webp"
            :alt="m.security.isolationShotAlt"
          />
        </figure>
        <NuxtLink class="more" :to="localePath('/for/client-work')">
          {{ m.security.isolationLink }} <ArrowRight :size="16" aria-hidden="true" />
        </NuxtLink>
      </section>

      <section id="vpn">
        <h2>{{ m.security.vpnTitle }}</h2>
        <p>{{ m.security.vpnP1 }}</p>
        <dl>
          <div>
            <dt>{{ m.security.vpnRegularTerm }}</dt>
            <dd>{{ m.security.vpnRegularDesc }}</dd>
          </div>
          <div>
            <dt>{{ m.security.vpnIsolatedTerm }}</dt>
            <dd>{{ m.security.vpnIsolatedDesc }}</dd>
          </div>
        </dl>
        <a class="more" :href="`${source}/docs/adr/0053-persistent-workspace-execution-isolation.md`">
          {{ m.security.vpnLink }} <ArrowUpRight :size="16" aria-hidden="true" />
        </a>
      </section>

      <section id="agent">
        <h2>{{ m.security.agentTitle }}</h2>
        <p>{{ m.security.agentP1 }}</p>
        <figure>
          <Screenshot
            file="workspace-agent-approval.webp"
            :alt="m.security.agentShotAlt"
          />
          <figcaption>{{ m.security.agentShotCaption }}</figcaption>
        </figure>
        <p>{{ m.security.agentP2 }}</p>
        <div class="links">
          <NuxtLink class="more" :to="localePath('/ai#permissions')">
            {{ m.security.agentPermissionsLink }} <ArrowRight :size="16" aria-hidden="true" />
          </NuxtLink>
          <a class="more" :href="`${source}/docs/security/agent-tool-threat-model.md`">
            {{ m.security.agentThreatModelLink }} <ArrowUpRight :size="16" aria-hidden="true" />
          </a>
        </div>
      </section>

      <section id="data">
        <h2>{{ m.security.dataTitle }}</h2>
        <p>{{ m.security.dataLede }}</p>
        <dl>
          <div v-for="(item, index) in m.security.dataItems" :key="index">
            <dt>{{ item.term }}</dt>
            <dd>
              <RichText
                :text="item.desc"
                :links="{ updateCode: `${source}/src/Asura.Updates/VelopackApplicationUpdateService.cs` }"
              />
            </dd>
          </div>
        </dl>
      </section>
    </TopicGuide>

    <div class="wrap finish">
      <h2 class="section-title">{{ m.security.finishTitle }}</h2>
      <NuxtLink class="btn btn--primary" :to="localePath('/start#download')">
        {{ m.security.finishCta }} <ArrowRight :size="17" aria-hidden="true" />
      </NuxtLink>
    </div>
  </main>
</template>

<style scoped>
dl { font-size: 16.5px; color: var(--muted); }
section h3 { margin-top: 32px; font-size: 21px; }
strong, dt { color: var(--text); font-weight: 650; }
figure { margin: 28px 0 0; }
figcaption { font-size: 14px; color: var(--faint); margin-top: 12px; }
.links { display: flex; flex-wrap: wrap; gap: 0 28px; }
.more { margin-top: 22px; font-size: 15px; }
details { margin-top: 26px; border-block: 1px solid var(--line-soft); }
details p { color: var(--muted); }
details p + p { margin-top: 16px; }
details + details { margin-top: 0; border-top: 0; }
summary {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 14px;
  cursor: pointer;
  padding-block: 18px;
  font-weight: 600;
  list-style: none;
}
summary::-webkit-details-marker { display: none; }
summary::after { content: '+'; font: 20px var(--mono); }
details[open] summary::after { content: '−'; }
details[open] { padding-bottom: 22px; }
summary + p { margin-top: 0; }
.flow {
  list-style: none;
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 22px;
  background: var(--bg-alt);
  padding: 26px;
  margin: 20px 0 24px;
  border: 1px solid var(--line-soft);
  border-radius: var(--radius);
}
.flow li { position: relative; font-size: 14px; color: var(--muted); line-height: 1.5; }
.flow strong { display: block; margin: 12px 0 4px; font-size: 16px; }
.flow svg { display: block; color: var(--accent); stroke-width: 1.65; }
.flow li:not(:last-child)::before,
.flow li:not(:last-child)::after { content: ''; position: absolute; }
.flow li:not(:last-child)::before {
  top: 12px;
  left: 38px;
  right: -8px;
  border-top: 1px solid var(--faint);
}
.flow li:not(:last-child)::after {
  top: 9px;
  right: -8px;
  width: 7px;
  height: 7px;
  border: solid var(--faint);
  border-width: 1px 1px 0 0;
  transform: rotate(45deg);
}
dl { margin: 26px 0 0; border-bottom: 1px solid var(--line-soft); }
dl div { display: grid; grid-template-columns: 28% 1fr; gap: 16px; padding: 20px 0; border-top: 1px solid var(--line-soft); }
dd { margin: 0; }
.finish {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 26px;
  padding-block: 56px;
  border-top: 1px solid var(--line-soft);
}
@media (max-width: 720px) {
  dl { font-size: 16px; }
  dl div { grid-template-columns: 1fr; gap: 5px; }
  .flow { grid-template-columns: 1fr; padding: 22px; gap: 30px; }
  .flow li { padding-left: 40px; }
  .flow svg { position: absolute; left: 0; top: 0; }
  .flow strong { margin-top: 0; }
  .flow li:not(:last-child)::before {
    inset: 34px auto -18px 12px;
    border-top: 0;
    border-left: 1px solid var(--faint);
  }
  .flow li:not(:last-child)::after { inset: auto auto -18px 9px; transform: rotate(135deg); }
}
</style>
