<script setup lang="ts">
import { ArrowUpRight } from '@lucide/vue'
import { builds, linuxInstallUrl, releasesUrl, repoUrl } from '~/content/facts'

const props = withDefaults(defineProps<{
  headingTag?: 'h1' | 'h2'
}>(), {
  headingTag: 'h1',
})

const cpu = ref<'x64' | 'arm64'>('x64')
const { current } = useDetectedBuild()
watch(current, build => {
  if (build?.arch === 'arm64') cpu.value = 'arm64'
})
const linux = computed(() => builds.filter(build => build.arch === cpu.value))
</script>

<template>
  <section id="download" class="section section--alt">
    <div class="wrap">
      <AsuraLogo class="mark" />
      <component :is="props.headingTag" class="section-title">Download Asura</component>
      <p class="section-lede">Free and open source (AGPL-3.0-only). Early alpha for macOS and Linux. Windows is on the way.</p>
      <div class="options">
        <div>
          <h3>macOS</h3>
          <p>Apple silicon · macOS 13 or later</p>
          <a class="btn btn--primary" :href="builds[0]!.url">Download .zip <ArrowUpRight :size="16" /></a>
          <p>Signed and notarized. Updates in the app.</p>
        </div>
        <div>
          <div class="row">
            <h3>Linux</h3>
            <div role="group" aria-label="Processor architecture">
              <button v-for="arch in (['x64', 'arm64'] as const)" :key="arch" :aria-pressed="cpu === arch" @click="cpu = arch">{{ arch }}</button>
            </div>
          </div>
          <p>Unsigned builds · X11 or XWayland</p>
          <div class="files">
            <a v-for="build in linux" :key="build.id" class="btn" :href="build.url" :title="build.fits">{{ build.file }}</a>
          </div>
          <p>Only the AppImage updates in the app. <a :href="linuxInstallUrl">Install guide</a></p>
        </div>
      </div>
      <p class="release"><a :href="releasesUrl">Release notes and SHA-256 checksums</a> · <a :href="`${repoUrl}#build-from-source`">Build from source</a></p>
    </div>
  </section>
</template>

<style scoped>
.wrap { max-width: 1020px; }
.mark { width: 44px; color: var(--accent); margin-bottom: 20px; }
.options { display: grid; grid-template-columns: 4fr 5fr; gap: 32px; margin: 44px 0; }
.options > div { border-top: 1px solid var(--line); padding-top: 22px; }
.row, .files { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
.row { justify-content: space-between; }
h3 { font-size: 26px; line-height: 36px; }
button { border: 1px solid transparent; background: none; border-radius: 6px; padding: 6px 12px; font: 13px var(--mono); }
button[aria-pressed=true] { background: var(--surface); border-color: var(--line); }
.options p, .release { font-size: 14px; color: var(--muted); margin-top: 10px; }
.btn { margin-block: 22px 6px; }
@media (max-width: 900px) {
  .options { grid-template-columns: 1fr; }
  .files { margin-block: 22px 6px; }
  .files .btn { margin: 0; }
}
</style>
