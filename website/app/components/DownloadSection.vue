<script setup lang="ts">
import { ArrowUpRight } from '@lucide/vue'
import { builds, linuxInstallUrl, releasesUrl, repoUrl } from '~/content/facts'

defineProps<{ standalone?: boolean }>()

const { m, buildFits } = useI18n()

const cpu = ref<'x64' | 'arm64'>('x64')
const { current } = useDetectedBuild()
watch(current, build => {
  if (build?.arch === 'arm64') cpu.value = 'arm64'
})
const linux = computed(() => builds.filter(build => build.arch === cpu.value))
</script>

<template>
  <section id="download" class="section" :class="standalone ? 'section--flush' : 'section--alt'">
    <div class="wrap">
      <AsuraLogo v-if="!standalone" class="mark" />
      <h2 class="section-title">{{ standalone ? m.downloadSection.titleStandalone : m.downloadSection.titleEmbedded }}</h2>
      <p v-if="!standalone" class="section-lede">{{ m.downloadSection.lede }}</p>
      <div class="options chapter">
        <div>
          <h3>macOS</h3>
          <p>{{ m.downloadSection.macosSubtitle }}</p>
          <div class="files">
            <a class="btn btn--primary" :href="builds[0]!.url">{{ m.downloadSection.downloadZip }} <ArrowUpRight :size="16" /></a>
          </div>
          <p>{{ m.downloadSection.macosNote }}</p>
        </div>
        <div>
          <div class="row">
            <h3>Linux</h3>
            <div role="group" :aria-label="m.downloadSection.archAria">
              <button v-for="arch in (['x64', 'arm64'] as const)" :key="arch" :aria-pressed="cpu === arch" @click="cpu = arch">{{ arch }}</button>
            </div>
          </div>
          <p>{{ m.downloadSection.linuxSubtitle }}</p>
          <div class="files">
            <a v-for="build in linux" :key="build.id" class="btn" :href="build.url" :title="buildFits(build.fitsKey)">{{ build.file }}</a>
          </div>
          <p><RichText :text="m.downloadSection.linuxNote" :links="{ linuxInstall: linuxInstallUrl }" /></p>
        </div>
      </div>
      <p class="release">
        <a :href="releasesUrl">{{ m.downloadSection.releaseNotes }}</a> · <a :href="`${repoUrl}#build-from-source`">{{ m.downloadSection.buildFromSource }}</a>
      </p>
    </div>
  </section>
</template>

<style scoped>
.section--flush { padding-block: clamp(42px, 5vw, 72px); }
.section--flush h2 { font-size: clamp(30px, 3vw, 42px); }
.section--flush .options { margin-top: 24px; }
.section-lede { text-wrap: balance; }
.mark { width: 44px; color: var(--orange); margin-bottom: 20px; }
.options { margin-block: 44px; }
.options > div { border-top: 1px solid var(--line); padding-top: 22px; }
.row, .files { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
.row { justify-content: space-between; }
.options h3 { margin: 0; font-size: 26px; line-height: 36px; }
button { border: 1px solid transparent; background: none; border-radius: 6px; padding: 6px 12px; font: 13px var(--mono); }
button[aria-pressed=true] { background: var(--surface); border-color: var(--line); }
.options p, .release { font-size: 14px; color: var(--muted); margin-top: 10px; }
.files { margin-top: 22px; }
.files + p { margin-top: 16px; }

@media (max-width: 430px) {
  .files { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .files .btn { justify-content: center; }
  .files .btn:only-child { grid-column: 1 / -1; }
}
</style>
