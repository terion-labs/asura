<script setup lang="ts">
import {
  Activity, ArrowLeft, ArrowRight, Check, ChevronDown, Columns2, Database,
  Globe, History, LayoutGrid, Maximize, Minus, PanelLeft, Plus, RefreshCw,
  RotateCcw, Server, Settings, ShieldCheck, Sparkles, SquareTerminal, X,
} from '@lucide/vue'

const steps = [
  { title: 'The gateway is returning 502s.', action: 'Check the logs', pane: 1 },
  { title: 'The new release points to the wrong database port.', action: 'Review the fix', pane: 0 },
  { title: 'Review the proposed rollback.', action: 'Approve once', pane: 2 },
  { title: 'The rollout finished. Check the gateway again.', action: 'Verify recovery', pane: 0 },
  { title: 'The gateway is serving requests again.', action: 'Replay demo', pane: 1 },
]
const panes = ['SSH', 'Browser', 'Agent']
const step = ref(0)
const pane = ref(1)
const current = computed(() => steps[step.value]!)
const fixed = computed(() => step.value === 4)
const demo = ref<HTMLElement>()
const next = ref<HTMLButtonElement>()

function select(index: number) {
  step.value = index % steps.length
  pane.value = current.value.pane
  next.value?.focus({ preventScroll: true })
}

function start() {
  select(0)
  demo.value?.scrollIntoView({ block: 'center' })
}
defineExpose({ start })

// Illustrative data only. All steps are local and never execute commands.
const samples = [5,7,4,6,8,5,6,4,7,5,9,6,11,6,8,8,10,6,9,7,12,9,8,13,10,10,15,11,14,32,23,47,43,72,52,68,62,80,65,72,53,69,61,82,77,85,68,75,63,69,74,61,77,65,82,72,85,68,82,78,89]
const chart = computed(() => {
  const series = fixed.value ? [...samples.slice(15), 65,48,29,23,10,8,5,7,6,5,7,4,5,3,2] : samples
  return series.map((y, x) => `${x * 5},${100 - y}`).join(' ')
})
</script>

<template>
  <section id="demo" ref="demo" aria-label="Interactive 502 incident simulation">
    <div class="window">
      <div class="bar" aria-hidden="true">
        <span class="lights"><i /><i /><i /></span>
        <PanelLeft />
        <span class="active"><Server /> Production <ChevronDown /></span>
        <span><SquareTerminal /> Staging</span>
        <span><Database /> Database</span>
        <Plus />
        <span class="spacer"><Globe /> Direct</span>
        <LayoutGrid /><Settings />
      </div>
      <div class="switch" role="group" aria-label="Demo panel">
        <button v-for="(name,i) in panes" :key="name" :aria-pressed="pane === i" @click="pane = i">{{ name }}</button>
      </div>
      <div class="panes">
        <section class="panel terminal" :class="{ selected: pane === 0 }">
          <h3><SquareTerminal /> prod-api <span class="connected">SSH</span> <Minus class="spacer" /><Columns2 /><Maximize /><X /></h3>
          <div class="shell">
            <div><b>ops@prod-api</b> <strong>~</strong> $ kubectl get pods</div>
            <pre>NAME                 READY   STATUS
gateway-7c9d         1/1     <b>Running</b>
api-6fd4             0/1     <span class="warn">CrashLoopBackOff</span>
postgres-0           1/1     <b>Running</b></pre>
            <br />
            <div><b>ops@prod-api</b> <strong>~</strong> $ curl -I localhost:3000</div>
            <div class="warn">HTTP/1.1 502 Bad Gateway</div>
            <div class="dim">server: nginx</div>
            <template v-if="step >= 1">
              <br />
              <div><b>ops@prod-api</b> <strong>~</strong> $ kubectl logs deploy/api --previous</div>
              <div class="warn">ERROR connect ECONNREFUSED db:5433</div>
              <div><b>ops@prod-api</b> <strong>~</strong> $ kubectl get svc db</div>
              <div>db  ClusterIP  10.0.0.8  &lt;none&gt;  5432/TCP</div>
            </template>
            <template v-if="step >= 3">
              <div><b>ops@prod-api</b> <strong>~</strong> $ kubectl rollout undo deployment/api</div>
              <b>deployment.apps/api rolled back</b>
            </template>
            <div v-if="fixed" class="ok">GET /health → 200 OK</div>
            <div><b>ops@prod-api</b> <strong>~</strong> $ <i class="cursor" /></div>
          </div>
          <div class="status">SSH · ops@10.0.1.42 <span class="spacer">Connected · UTF-8</span></div>
        </section>
        <section class="panel browser" :class="{ selected: pane === 1 }">
          <h3><Globe /> prod-api <ChevronDown /><ArrowLeft /><span class="address">localhost:9090</span><RefreshCw /></h3>
          <div class="dashboard">
            <div class="service"><Activity /> API gateway</div>
            <div class="metric">
              <span>HTTP status</span><span>Last 15 min <ChevronDown /></span>
            </div>
            <div class="reading" :class="{ ok: fixed }">{{ fixed ? '200 OK' : '502 Bad Gateway' }}</div>
            <svg class="graph" viewBox="0 0 300 104" preserveAspectRatio="none" role="img" :aria-label="fixed ? 'Error rate falls back to zero' : 'Error rate spikes after the deploy'">
              <defs>
                <linearGradient id="area" x1="0" y1="0" x2="0" y2="1">
                  <stop stop-color="currentColor" stop-opacity=".45" />
                  <stop offset="1" stop-color="currentColor" stop-opacity="0" />
                </linearGradient>
              </defs>
              <path v-for="y in [5,35,65,95]" :key="y" :d="`M0 ${y}h300`" stroke="#ffffff20" stroke-dasharray="3 3" />
              <polygon :points="`0,104 ${chart} 300,104`" fill="url(#area)" />
              <polyline :points="chart" stroke="currentColor" fill="none" stroke-width="2" stroke-linejoin="round" />
            </svg>
            <div class="metric"><span>5xx errors</span><span>Now</span></div>
            <div class="endpoint">GET /health <b :class="fixed ? 'ok' : 'warn'">{{ fixed ? '200' : '502' }}</b></div>
            <div class="endpoint">GET /orders <b :class="fixed ? 'ok' : 'warn'">{{ fixed ? '200' : '502' }}</b></div>
          </div>
        </section>
        <section class="panel agent" :class="{ selected: pane === 2 }">
          <h3><Sparkles /> AI Agent <History class="spacer" /><Plus /><X /></h3>
          <div class="chat">
            <div class="question">Why is the API returning 502s after the last deploy?</div>
            <div class="trace"><Check /> Checked gateway status</div>
            <div v-if="step" class="trace"><Check /> Read pod logs</div>
            <p v-if="!step">The gateway is up, but the API pod keeps restarting. I’ll check the container logs.</p>
            <p v-else-if="step < 3">The new release connects to port 5433. Postgres listens on 5432. The previous revision used the correct port.</p>
            <p v-else-if="!fixed">The rollback is complete. The API pod is ready. Let’s verify the response in the browser.</p>
            <p v-else>The gateway returned 200 OK for both endpoints. The error rate is back down.</p>
            <div v-if="step === 2" class="review">
              <strong><ShieldCheck /> Approval required</strong>
              <div>kubectl rollout undo deployment/api</div>
            </div>
            <div v-else-if="step >= 3" class="trace"><Check /> Rollback approved once</div>
          </div>
          <div class="ask">Ask Asura…<span><ShieldCheck /> Ask <ChevronDown /></span></div>
        </section>
      </div>
    </div>

    <div class="controls">
      <div aria-live="polite" aria-atomic="true">
        <small>Simulation · {{ step + 1 }} / {{ steps.length }}</small>
        <p>{{ current.title }}</p>
      </div>
      <div class="actions">
        <button v-if="step" class="btn" @click="select(step - 1)">
          <ArrowLeft v-if="step !== 2" :size="17" /> {{ step === 2 ? 'Decline' : 'Back' }}
        </button>
        <button ref="next" class="btn btn--primary" @click="select(step + 1)">
          {{ current.action }} <component :is="fixed ? RotateCcw : ArrowRight" :size="16" />
        </button>
      </div>
    </div>
  </section>
</template>

<style scoped>
#demo { width: min(83%, 1120px); margin: 46px auto 0; }
.window {
  --edge: #353535;
  --quiet: #a7a6a4;
  color: #f1f0ec;
  background: #171717;
  border-radius: 15px;
  padding: 0 8px 8px;
  box-shadow: 0 22px 58px -14px #29170250, 0 0 0 5px #fffcf557, 0 0 0 6px #39281833;
  font-size: clamp(11px, .94vw, 13px);
}
.bar, .bar span, h3, .status, .trace, .service, .metric, .metric span, .endpoint,
.actions, .controls, .ask span, .review strong { display: flex; align-items: center; gap: 9px; }
.bar { height: 3.45em; padding: 0 .65em; gap: 1.2em; color: var(--quiet); }
.bar span { font-weight: 540; padding: .35em .6em; }
.bar .lights { gap: 6px; padding-left: 0; }
.lights i { width: 11px; height: 11px; border-radius: 50%; background: #ff6059; }
.lights i:nth-child(2) { background: #febe2e; }
.lights i:nth-child(3) { background: #28c840; }
.bar .active { background: #383430; color: #fff; border-radius: 6px; padding-inline: 14px; }
.spacer { margin-left: auto; }
.window :deep(svg:not(.graph)) { width: 1.15em; height: 1.15em; flex: none; stroke-width: 1.7; }
.panes { display: grid; grid-template-columns: 1.3fr 1.05fr 1fr; gap: 6px; }
.panel { background: #202020; border: 1px solid var(--edge); border-radius: 9px; display: flex; flex-direction: column; min-width: 0; }
h3 { font-size: 1em; height: 3.2em; background: #272727; border-bottom: 1px solid var(--edge); border-radius: 9px 9px 0 0; padding-inline: 1em; letter-spacing: 0; }
h3 svg { color: var(--quiet); }
h3 svg:first-child, .active svg:first-child, .review strong { color: #ff994a; }
.connected { font-size: .78em; font-weight: 500; display: flex; gap: 6px; align-items: center; color: #b0d3b5; }
.connected::before { content: ''; width: 6px; height: 6px; border-radius: 50%; background: #76ce90; }
.terminal { border-color: #a5612a; }
.shell { font: .89em/1.65 var(--mono); padding: 1.4em; overflow-wrap: anywhere; }
pre { font: inherit; margin: .7em 0 0; }
.shell b, .trace svg, .ok { color: #80dca5; font-weight: 500; }
.shell strong { color: #91caff; }
.dim, .trace, .metric, .status, .ask { color: var(--quiet); }
.warn { color: #ff8876; }
.cursor { display: inline-block; height: 1.1em; width: .6em; background: #ecebe7; vertical-align: middle; }
.status { margin-top: auto; padding: .65em 1.3em; border-top: 1px solid var(--edge); font-size: .8em; }
.address { flex: 1; background: #171717; padding: 5px 8px; border-radius: 5px; font-weight: 450; font-size: .88em; }
.dashboard { padding: 1.55em; background: #191a1c; border-radius: 0 0 9px 9px; flex: 1; }
.service { font-weight: 640; font-size: 1.17em; margin-bottom: 1.5em; }
.service svg { color: #fa8541; }
.metric, .endpoint, .controls { justify-content: space-between; }
.metric, .trace { font-size: .92em; }
.reading { font-size: 1.65em; letter-spacing: -.04em; font-weight: 550; }
.graph { display: block; margin-top: .8em; width: 100%; height: 8.2em; color: #ff894b; }
.ok + .graph { color: #80dca5; }
.endpoint { font: .88em var(--mono); margin-top: 1.25em; padding-top: 1em; border-top: 1px solid var(--edge); }
.chat { padding: 1.2em; line-height: 1.5; font-size: 1.05em; }
.question { border-radius: .8em; padding: .85em 1em; background: #403226; margin: 0 0 1.4em 1em; }
.trace { margin: .6em 0; }
.chat p { margin: 1em 0; }
.review { border: 1px solid #ab6937; padding: .75em; border-radius: 8px; }
.review div { font: .85em/1.5 var(--mono); margin-top: .5em; }
.ask { margin: auto .95em .95em; border: 1px solid #424242; padding: .85em 1em; border-radius: 9px; }
.ask span { margin-top: 1.5em; font-size: .87em; }
.switch { display: none; }
.controls { padding: 28px 0 36px; border-bottom: 1px solid var(--line); }
small { color: var(--accent); font: 12px var(--mono); text-transform: uppercase; letter-spacing: .1em; }
.controls p { font-size: 18px; font-weight: 540; margin-top: 4px; }
.btn { white-space: nowrap; }
@media (max-width: 1150px) {
  #demo { width: 93%; }
  .shell { padding: 1em; font-size: .84em; }
  .dashboard, .chat { padding: 1em; }
}
@media (max-width: 940px) {
  .panes { display: block; }
  .panel { display: none; min-height: 376px; }
  .panel.selected { display: flex; }
  .window { font-size: 13px; }
  .bar > :nth-child(n+4):not(.spacer) { display: none; }
  .switch { display: flex; }
  .switch button { padding: 12px 0; flex: 1; border: 0; border-bottom: 2px solid transparent; background: none; color: var(--quiet); }
  .switch [aria-pressed="true"] { border-color: #f98642; color: white; }
  .controls { align-items: start; flex-direction: column; gap: 16px; }
}
@media (min-width: 601px) and (max-width: 820px) {
  #demo { margin-top: 15vw; }
}
@media (max-width: 600px) {
  #demo { width: 92%; margin-top: 27vw; }
  .window { font-size: 12px; }
  .bar { gap: 8px; }
  .bar .active { padding-inline: 8px; }
  .controls { padding: 18px 4px 28px; }
  .controls p { font-size: 16px; }
  .btn { font-size: 14px; padding: 11px 14px; }
}
@media (max-width: 380px) {
  .bar > :nth-child(2) { display: none; }
  .shell { font-size: 2.5vw; }
  .btn { padding-inline: 9px; }
}
</style>
