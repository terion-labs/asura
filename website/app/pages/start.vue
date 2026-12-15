<script setup lang="ts">
import { ArrowRight } from '@lucide/vue'
import { linuxInstallUrl, repoUrl } from '~/content/facts'

const { m, fmt, localePath, localizedFacts } = useI18n()

useSitePage(
  () => m.value.start.metaTitle,
  () => m.value.start.metaDescription,
)

const linuxTab = ref<'deb' | 'rpm' | 'appimage'>('deb')

const installCmds: Record<'deb' | 'rpm' | 'appimage', string> = {
  deb: `curl -fLO https://github.com/terion-labs/asura/releases/latest/download/Asura-linux-x64.deb
sudo apt install ./Asura-linux-x64.deb`,
  rpm: `curl -fLO https://github.com/terion-labs/asura/releases/latest/download/Asura-linux-x64.rpm
sudo dnf install ./Asura-linux-x64.rpm`,
  appimage: `curl -fLO https://github.com/terion-labs/asura/releases/latest/download/Asura-x86_64.AppImage
chmod +x Asura-x86_64.AppImage
./Asura-x86_64.AppImage`,
}

const installCommands = computed(() => ({
  deb: { label: m.value.start.installTabs.deb.label, cmd: installCmds.deb, note: m.value.start.installTabs.deb.note },
  rpm: { label: m.value.start.installTabs.rpm.label, cmd: installCmds.rpm, note: m.value.start.installTabs.rpm.note },
  appimage: { label: m.value.start.installTabs.appimage.label, cmd: installCmds.appimage, note: m.value.start.installTabs.appimage.note },
}))

const troubleshooting = computed(() => {
  const { shipped, linux, upcoming } = localizedFacts.value.platforms
  return m.value.start.faqs.map(item => ({
    q: item.q,
    a: fmt(item.a, { shipped, linux, upcoming }),
  }))
})
</script>

<template>
  <main>
    <PageHero
      art="start"
      :headline="m.start.heroHeadline"
      :emphasis="m.start.heroEmphasis"
      :lede="m.start.heroLede"
    >
      <DownloadButton />
      <a class="btn" href="#install">{{ m.start.heroCta }} <ArrowRight :size="17" aria-hidden="true" /></a>
    </PageHero>

    <DownloadSection standalone />

    <section id="install" class="wrap section chapter">
      <div>
        <h2 class="section-title">{{ m.start.installTitle }}</h2>
        <p class="section-lede">{{ m.start.installLede }}</p>
        <a class="more" :href="linuxInstallUrl">
          {{ m.start.installMore }} <ArrowRight :size="17" aria-hidden="true" />
        </a>
      </div>

      <div class="install-box">
        <div class="install-tabs" role="tablist" :aria-label="m.start.installTabsAria">
          <button
            v-for="(item, key) in installCommands"
            :key="key"
            type="button"
            role="tab"
            :aria-selected="linuxTab === key"
            :class="{ on: linuxTab === key }"
            @click="linuxTab = key"
          >
            {{ item.label }}
          </button>
        </div>
        <pre class="code-block"><code>{{ installCommands[linuxTab].cmd }}</code></pre>
        <p class="install-note">{{ installCommands[linuxTab].note }}</p>
      </div>
    </section>

    <section id="first-session" class="section section--alt">
      <div class="wrap chapter">
        <div>
          <h2 class="section-title">{{ m.start.firstSessionTitle }}</h2>
          <p class="section-lede">{{ m.start.firstSessionLede }}</p>
        </div>
        <div class="rows">
          <div v-for="(step, index) in m.start.firstSessionSteps" :key="index">
            <h3>{{ step.title }}</h3>
            <p><RichText :text="step.body" /></p>
            <NuxtLink v-if="index === m.start.firstSessionSteps.length - 1" class="more" :to="localePath('/workspace')">
              {{ m.start.firstSessionMore }} <ArrowRight :size="17" aria-hidden="true" />
            </NuxtLink>
          </div>
        </div>
      </div>
    </section>

    <FaqList :faqs="troubleshooting" :title="m.start.faqTitle" />

    <div class="wrap onward">
      <a :href="`${repoUrl}#build-from-source`">{{ m.start.onwardBuild }}</a>
      <NuxtLink :to="localePath('/ai')">{{ m.start.onwardAi }}</NuxtLink>
    </div>
  </main>
</template>

<style scoped>
.install-box {
  min-width: 0;
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  padding: 20px 22px;
}

.install-tabs {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-bottom: 14px;
}

.install-tabs button {
  border: 1px solid var(--line-soft);
  background: var(--bg-alt);
  color: var(--muted);
  font-size: 13px;
  font-weight: 550;
  padding: 6px 12px;
  border-radius: 3px;
}

.install-tabs button.on {
  background: var(--text);
  border-color: var(--text);
  color: var(--surface);
}

.code-block {
  margin: 0;
  padding: 16px 18px;
  border-radius: var(--radius);
  background: var(--bg-alt);
  color: var(--text);
  font-size: 13px;
  line-height: 1.6;
  overflow-x: auto;
}

html[data-theme="dark"] .code-block {
  background: var(--bg);
  color: var(--text);
}

.code-block code {
  background: transparent;
  border: 0;
  padding: 0;
  color: inherit;
  font-size: inherit;
}

.install-note {
  margin-top: 12px;
  font-size: 13.5px;
  color: var(--faint);
}

.onward {
  display: flex;
  justify-content: space-between;
  gap: 18px;
  flex-wrap: wrap;
  padding-bottom: 64px;
  font-size: 14.5px;
}

.onward a {
  color: var(--muted);
  text-decoration: none;
  font-weight: 550;
}

.onward a:hover {
  color: var(--accent);
}

code { overflow-wrap: anywhere; }
</style>
