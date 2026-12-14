<script setup lang="ts">
import {
  ArrowUp, Bot, Box, Check, ChevronDown, CircleCheck, Cloud, Columns2,
  Maximize, Minus, RefreshCw, Search, Shield, SquareTerminal, X,
} from '@lucide/vue'

const props = defineProps<{
  time: number
  openAgent: number
  ask: number
  review: number
  approve: number
  glow: number
}>()
const approval = ref<HTMLElement>()
const composer = ref<HTMLElement>()
defineExpose({ approval, composer })

const { m } = useI18n()
const prompt = computed(() => m.value.rolloutPanel.prompt)
const progress = (start: number, length = 200) => Math.min(1, Math.max(0, (props.time - start) / length))
const sent = computed(() => props.time >= props.ask + 1300)
const approved = computed(() => props.time >= props.approve)
const pods = [
  { id: 'k4h2s', node: 'worker-01' },
  { id: 'q69cx', node: 'worker-02' },
  { id: 'f8dzn', node: 'worker-03' },
]
const command = './relay migrate 042'
const applied = computed(() => props.time >= props.approve + 1300)
</script>

<template>
  <div class="cluster" :class="{ expanded: time < openAgent }">
    <div class="panels">
      <div class="workload">
        <div v-if="glow && !approved" class="takeover" :style="{ opacity: glow }" />
        <div class="bar">
          <i /><strong>{{ m.rolloutPanel.staging }} <ChevronDown /></strong> Kubernetes
          <span /><RefreshCw /><Minus /><Maximize /><Columns2 /><X />
        </div>
        <div class="resources">
          <aside>
            <b><Cloud /> staging</b>
            <div class="faint"><ChevronDown /> {{ m.rolloutPanel.cluster }}</div>
            <div>{{ m.rolloutPanel.nodes }}</div><div>{{ m.rolloutPanel.namespaces }}</div><div>{{ m.rolloutPanel.events }}</div>
            <div class="faint"><ChevronDown /> {{ m.rolloutPanel.workloads }}</div>
            <div class="selected">{{ m.rolloutPanel.pods }}</div>
            <div>{{ m.rolloutPanel.deployments }}</div><div>{{ m.rolloutPanel.replicaSets }}</div><div>{{ m.rolloutPanel.jobs }}</div>
          </aside>
          <div class="list">
            <div class="tools"><b>{{ m.rolloutPanel.pods }}</b> <strong>staging <ChevronDown /></strong><span class="search"><Search /> relay</span></div>
            <div class="row head"><span>{{ m.rolloutPanel.colName }}</span><span>{{ m.rolloutPanel.colReady }}</span><span class="node">{{ m.rolloutPanel.colNode }}</span><span>{{ m.rolloutPanel.colStatus }}</span></div>
            <div v-for="(pod, index) in pods" :key="pod.id" class="row" :class="{ selected: index === 2 }">
              <span>relay-7bd9c-{{ pod.id }}</span>
              <span>1/1</span><span class="node">{{ pod.node }}</span><span class="ok">{{ m.rolloutPanel.statusRunning }}</span>
            </div>
            <div class="inspector">
              <b><Box /> relay-7bd9c-f8dzn</b>
              <div class="tabs"><span>{{ m.rolloutPanel.tabOverview }}</span><span class="selected">{{ m.rolloutPanel.tabLogs }}</span><span>{{ m.rolloutPanel.tabPorts }}</span><span>{{ m.rolloutPanel.tabActions }}</span></div>
              <div class="logs">
                <div>INFO   Starting relay:v42</div>
                <div class="ok">GET    /healthz    200</div>
                <div class="bad">POST   /api/bookings    500</div>
                <div class="bad">ERROR  column "zone_id" does not exist</div>
              </div>
            </div>
          </div>
        </div>
      </div>
      <div class="pod">
        <div v-if="glow && approved" class="takeover" :style="{ opacity: glow }" />
        <div class="bar"><SquareTerminal /> relay-7bd9c-f8dzn <span /> staging <Columns2 /><X /></div>
        <div class="output">
          <div>$ ./relay migrate status</div>
          <div class="amber">Pending  042_add_zone_id</div>
          <div>$ {{ command.slice(0, Math.floor(command.length * progress(approve + 100, 700))) }}</div>
          <div v-if="applied" class="ok">✓ 042 applied · bookings.zone_id</div>
          <div v-else-if="time >= approve + 800">Applying 042…</div>
        </div>
      </div>
    </div>

    <div
      class="agent"
      :style="{
        opacity: progress(openAgent, 180),
        clipPath: `inset(0 0 0 ${(1 - progress(openAgent, 260)) ** 3 * 100}%)`,
      }"
    >
      <div class="bar">
        <Bot class="amber" /> {{ m.rolloutPanel.aiAgent }} <span /><span class="mode">{{ m.rolloutPanel.modeAsk }}</span>
      </div>
      <div class="thread">
        <p class="question" :style="{
          opacity: progress(ask + 1300),
          transform: `translateY(${(1 - progress(ask + 1300)) * 14}px)`,
        }">{{ prompt }}</p>
        <div class="activity" :style="{ opacity: progress(ask + 1500) }">
          <Check v-if="time >= ask + 2200" /><Search v-else /> {{ time < ask + 2200 ? m.rolloutPanel.readingLogs : m.rolloutPanel.checkedLogs }}
        </div>
        <p :style="{ opacity: progress(ask + 2200) }"><RichText :text="m.rolloutPanel.agentSummary" /></p>
        <div class="review" :style="{ opacity: progress(review) }">
          <b :class="approved ? 'ok' : 'amber'">
            <component :is="approved ? CircleCheck : Shield" />
            {{ approved ? m.rolloutPanel.approvedOnce : m.rolloutPanel.approvalRequired }}
          </b>
          <div class="change">
            <span>staging · relay-7bd9c-f8dzn</span>
            <div class="amber">{{ command }}</div>
          </div>
          <div class="buttons" :style="{ visibility: approved ? 'hidden' : 'visible' }"><strong>{{ m.rolloutPanel.deny }}</strong><strong ref="approval">{{ m.rolloutPanel.approveOnce }}</strong></div>
          <div v-if="approved" class="result" :class="{ ok: applied }">
            <CircleCheck v-if="applied" />
            {{ applied ? m.rolloutPanel.migrationApplied : m.rolloutPanel.runningMigration }}
          </div>
        </div>
      </div>
      <div ref="composer" class="composer">
        <span v-if="time < ask || sent" class="faint">{{ m.rolloutPanel.composerPlaceholder }}</span>
        <span v-else>{{ prompt.slice(0, Math.floor(prompt.length * progress(ask, 1150))) }}▏</span>
        <ArrowUp />
      </div>
    </div>
  </div>
</template>

<style scoped>
.cluster {
  grid-area: terminal-start / terminal-start / sql-end / browser-end;
  z-index: 1;
  display: grid;
  grid-template-columns: 1fr max(23em, 25.5%);
  gap: .55em;
  background: #1c1c1c;
  font-size: var(--panel-font-size);
  min-height: 0;
  overflow: hidden;
}
.panels { grid-area: 1 / 1; display: grid; grid-template-rows: 1fr auto; gap: .55em; min-height: 0; }
.workload, .pod { position: relative; }
.pod { background: #1c1c1c; border: 1px solid #414141; border-radius: .75em; overflow: hidden; }
.output { font: 1em/1.55 var(--mono); padding: .7em 1.1em; height: 7.6em; }
/* ShellAgentPanelGlowShadow scaled with the simulated panel's type size. */
.takeover {
  position: absolute;
  inset: 0;
  border: 2px solid #ff8400;
  border-radius: inherit;
  pointer-events: none;
  background: #ff840010;
  box-shadow:
    inset 0 0 14em #ff840046,
    inset 0 0 7em #ff84005c,
    inset 0 0 3.2em #ff84007a,
    inset 0 0 1.1em #ff8400c0;
}
.expanded .panels { grid-column: 1 / -1; }
.agent { grid-area: 1 / 2; }
.workload, .agent { background: #141414; border: 1px solid #cc7a24; border-radius: .75em; overflow: hidden; }
.agent { display: flex; flex-direction: column; background: #232323; border-color: #414141; }
.bar, .tools, .tabs, .result, aside div, strong, b, .search, .activity, .buttons, .composer {
  display: flex;
  align-items: center;
  gap: .6em;
}
.bar { padding: 0 1em; height: var(--panel-header-height); font-size: var(--header-font-size); flex: none; font-weight: 600; background: #262626; }
.bar span:first-of-type { flex: 1; }
.bar i { width: .65em; height: .65em; border-radius: 50%; background: #63d88a; }
.resources { display: grid; grid-template-columns: 24% 76%; height: calc(100% - var(--panel-header-height)); }
aside, .inspector { padding: 1em; }
aside { border-right: 1px solid #363636; }
aside div { padding: .5em 0 .5em 1em; }
.faint { color: #aaa; }
aside .faint { margin-top: .7em; padding-left: 0; }
.tools { padding: .85em; gap: 1em; }
strong, .search, .mode { background: #3a3a3a; border-radius: .35em; padding: .35em .7em; font-weight: 500; }
.search { border: 1px solid #444; background: #1e1e1e; flex: 1; }
.row { display: grid; grid-template-columns: 2fr .78fr 1.2fr 1fr; padding: .65em .85em; font-size: .94em; }
.head { background: #262626; }
.selected { background: #3e3e3e; border-radius: .35em; }
.amber, .mode { color: #ffbe63; }
.ok { color: #83e6a0; }
.bad { color: #ff9288; }
.inspector { border-top: 1px solid #414141; background: #202020; flex: 1; }
.list { display: flex; flex-direction: column; }
.tabs { margin: .65em 0; padding: .2em; background: #181818; }
.tabs span { padding: .4em 0; text-align: center; flex: 1; }
.logs .bad { background: #402724; }
.logs, .change { font: .96em/1.8 var(--mono); white-space: pre; }
.thread { padding: 1.3em; line-height: 1.5; font-size: 1.08em; }
.thread p b, .thread p :deep(strong) { display: inline; font-family: var(--mono); background: none; padding: 0; font-weight: 700; }
.question { background: #383838; border-radius: .75em .75em .1em .75em; padding: .7em 1em; margin-left: 1em; }
.activity { color: #b6b5b4; margin: 1.2em 0 .8em; font-size: .9em; }
.review { position: relative; border: 1px solid #827154; margin-top: 1.1em; padding: 1em; background: #292929; border-radius: .6em; }
.change { padding: .75em; background: #181818; margin: .8em 0; border-radius: .45em; }
.change span { color: #ccc; font: .96em var(--sans); }
.buttons strong { flex: 1; justify-content: center; padding: .55em .2em; }
.buttons strong:last-child, .composer svg { background: #b96104; color: white; font-weight: 700; }
.result { position: absolute; bottom: 1em; font-size: .94em; min-height: 2.7em; }
.composer { padding: .9em; background: #181818; border: 1px solid #414141; border-radius: .6em; margin: auto 1em 1em; min-height: 4.7em; justify-content: space-between; }
.cluster .composer :deep(svg.lucide) { padding: .4em; border-radius: 50%; width: 2em; height: 2em; }
@container (max-width: 1000px) {
  aside { display: none; }
  .resources { display: block; }
  .thread { font-size: 1.04em; padding: 1em; }
}
@container (max-width: 695px) {
  .cluster { grid-column: 1; grid-template-columns: 1fr; grid-template-rows: auto 1fr; }
  .agent { grid-area: 2 / 1; }
  .expanded .panels { grid-row: 1 / -1; }
  .expanded .inspector { padding: 1em; }
  .expanded .inspector b, .expanded .tabs, .expanded .list > .tools { display: flex; }
  .expanded .row { padding-block: .7em; }
  .expanded .logs { line-height: 2; }
  .node, .inspector b, .tabs, .tools .search, .resources .tools { display: none; }
  .row { grid-template-columns: 2fr .78fr 1fr; padding-block: .3em; }
  .inspector { padding: .5em 1em; }
  .cluster:not(.expanded) .row { display: none; }
  .cluster:not(.expanded) .logs { line-height: 1.45; }
  .cluster:not(.expanded) .logs div:first-child { display: none; }
  .cluster:not(.expanded) .output { font-size: .96em; line-height: 1.42; height: 6.5em; padding: .35em 1em; }
  .thread { padding: .65em 1em; }
  .question { padding: .5em .8em; }
  .activity, .review { margin: .55em 0; }
  .review { padding: .6em; }
  .result { bottom: .6em; }
  .change { margin: .45em 0; padding: .4em .7em; }
  .composer { padding: .55em; min-height: 3.6em; }
}
@media (prefers-reduced-motion: reduce) {
  .agent { clip-path: none !important; }
  .takeover { background: transparent; box-shadow: none; }
}
</style>
