<script setup lang="ts">
import { Laptop, Pause, Play, RotateCcw, Server, SquareTerminal, Wifi, WifiOff } from '@lucide/vue'

const { m } = useI18n()

const stage = ref<HTMLElement>()
const { time, paused, finished, toggle, sceneOpacity } = useFilm(stage, 8000)
const offline = computed(() => time.value >= 2200 && time.value < 5200)
const attached = computed(() => time.value >= 5200)
const built = computed(() => time.value >= 4400)
const caption = computed(() => {
  if (attached.value) return m.value.sessionContinuity.captionAttached
  if (offline.value) return m.value.sessionContinuity.captionOffline
  return m.value.sessionContinuity.captionStart
})
</script>

<template>
  <figure ref="stage" class="continuity">
    <div class="example" aria-hidden="true">
      <div class="link" :class="{ offline }">
        <span><Laptop /> {{ m.sessionContinuity.laptop }}</span>
        <i /><component :is="offline ? WifiOff : Wifi" /><i />
        <span><Server /> {{ m.sessionContinuity.server }}</span>
      </div>
      <div class="machine">
        <div class="shell-title">
          <SquareTerminal :size="16" /> remote-dev-server
          <span :class="{ warning: offline }">{{ offline ? m.sessionContinuity.reconnecting : attached ? m.sessionContinuity.reattached : m.sessionContinuity.connected }}</span>
        </div>
        <div class="output" :style="{ opacity: sceneOpacity }">
          <div class="path">~/relay <span>main</span></div>
          <div><b>$</b> pnpm build</div>
          <div class="dim">Building for production…</div>
          <div v-show="time > 950"><b>✓</b> Compiled 324 modules</div>
          <div v-show="time > 1650">Bundling assets…</div>
          <div v-show="attached"><b>✓</b> Generated dist/index.html</div>
          <div v-show="attached"><b>✓</b> Build complete in 4.4s</div>
          <div v-show="attached"><b>$</b> ▍</div>
        </div>
        <div class="session">tmux · asura-relay <span>SSH</span></div>
      </div>
      <div class="job">
        <span>{{ m.sessionContinuity.remoteBuild }}</span>
        <div class="track"><i :style="{ transform: `translateX(${Math.min(time / 4400, 1) * 100 - 100}%)` }" /></div>
        <strong>{{ built ? m.sessionContinuity.complete : m.sessionContinuity.running }}</strong>
      </div>
    </div>
    <figcaption>
      <button type="button" :aria-label="finished ? m.sessionContinuity.replayAria : paused ? m.sessionContinuity.playAria : m.sessionContinuity.pauseAria" @click="toggle">
        <component :is="finished ? RotateCcw : paused ? Play : Pause" :size="16" />
      </button>
      <span>{{ caption }}</span>
    </figcaption>
    <span class="description">{{ m.sessionContinuity.description }}</span>
  </figure>
</template>

<style scoped>
.continuity { margin: 0; container-type: inline-size; }
.example { font-size: clamp(12px, 2.85cqw, 17px); }
.link, .link span, .shell-title, .session, .job, figcaption {
  display: flex;
  align-items: center;
  gap: .65em;
}
.link { padding: 0 .25em 1.1em; font-weight: 600; }
.link svg { width: 1.3em; height: 1.3em; }
.link i { flex: 1; border-top: 1px solid #948775; }
.link > svg { color: var(--success); }
.offline > svg { color: var(--accent); }
.offline i { border-top-style: dashed; }
.machine {
  border-radius: 12px;
  overflow: hidden;
  background: #1c1c1c;
  color: #f4efe9;
  border: 1px solid #3b3937;
  box-shadow: 0 20px 46px -24px #38291588;
}
.shell-title, .session { background: #272727; padding: .85em 1.3em; font-size: .85em; font-weight: 600; }
.shell-title span, .session span { margin-left: auto; }
.shell-title span, b { color: #8ee4ab; }
.shell-title .warning { color: #ffbb71; }
.output { font: 1em/1.72 var(--mono); padding: 1.35em; height: 16.8em; }
.path { color: #9bcbee; margin-bottom: .35em; }
.path span, .dim { color: #b2b1af; }
.session { font: .82em var(--mono); color: #c1c1bf; }
.job { font-size: .9em; margin-top: 1.65em; font-weight: 600; }
.track { flex: 1; height: .36em; background: var(--line); border-radius: 1em; overflow: hidden; }
.track i { display: block; background: var(--success); height: 100%; }
.job strong { color: var(--success); min-width: 5em; text-align: right; }
figcaption { color: var(--muted); font-size: 15px; margin-top: 1.1em; min-height: 3.2em; }
button { display: grid; place-items: center; border: 1px solid var(--line); border-radius: 50%; background: var(--surface); width: 36px; height: 36px; flex: none; }
.description { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
@media (hover: hover) and (pointer: fine) {
  button:hover { color: var(--accent); border-color: currentColor; }
}
@container (max-width: 360px) {
  .shell-title { padding-inline: .8em; font-size: .84em; }
  .output { padding-inline: 1em; }
  figcaption { font-size: 14px; }
}
</style>
