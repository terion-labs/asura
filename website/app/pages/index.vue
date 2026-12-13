<script setup lang="ts">
import { ArrowRight, ArrowUpRight, Cable, Database, Globe, PanelsTopLeft, Play, Server, SquareTerminal } from '@lucide/vue'
import { workflows } from '~/content/workflows'

useSitePage('The AI workspace for infrastructure', 'Follow a failed request from a private dashboard to Kubernetes logs and a database. Use Asura’s native desktop tools over SSH, with your own AI model or by hand.')
const base = useRuntimeConfig().app.baseURL
const demo = ref<{ start: () => void }>()
const environments = [
  { name: 'Client A', network: 'WireGuard', login: 'admin@north', host: 'north-api', data: 'Postgres · north' },
  { name: 'Client B', network: 'Tailscale', login: 'ops@south', host: 'south-web', data: 'MySQL · south' },
]
</script>

<template>
  <main>
    <div class="landscape">
      <div class="intro">
        <img class="ridge" :src="`${base}ridge.webp`" alt="" fetchpriority="high" width="1774" height="887" />
        <section class="hero">
          <h1>The AI workspace<br /><em>for infrastructure.</em></h1>
          <p>Trace a failed request from a private dashboard to the pod logs and the database. Asura runs on your desktop and reaches your servers over SSH.</p>
          <div class="ctas">
            <DownloadButton />
            <button class="btn try" @click="demo?.start()">
              <Play :size="15" fill="currentColor" /> Try the 502 demo
            </button>
          </div>
          <div class="availability">Open source <i /> Early alpha <i /> <span>macOS<span class="chip"> (Apple silicon)</span> &amp; Linux</span></div>
        </section>
      </div>
      <IncidentDemo ref="demo" />
    </div>

    <section id="workflows" class="wrap jobs">
      <p class="eyebrow">Field guides</p>
      <h2 class="section-title">What brought you here?</h2>
      <NuxtLink v-for="(guide, i) in workflows" :key="guide.slug" :to="`/workflows/${guide.slug}`">
        <span>0{{ i + 1 }}</span>
        <h3>{{ guide.title }}</h3>
        <small>{{ guide.tools }}</small>
        <ArrowUpRight />
      </NuxtLink>
    </section>

    <section class="section section--alt">
      <div class="wrap context">
        <div>
          <p class="eyebrow">Inside a workspace</p>
          <h2 class="section-title">Same address.<br /><em>Different clients.</em></h2>
          <p class="section-lede">Both clients call their dashboard <code>admin.internal</code>. One needs WireGuard. The other uses Tailscale. Give each a workspace with its own route, browser session and saved layout.</p>
          <p class="section-lede">Keep both signed in. Your laptop’s other apps stay on their usual network.</p>
          <NuxtLink class="more" to="/workspace">Explore the workspace <ArrowRight :size="17" /></NuxtLink>
        </div>
        <div class="routes">
          <div v-for="env in environments" :key="env.name">
            <h3><PanelsTopLeft /> {{ env.name }}</h3>
            <p><Cable /> {{ env.network }}</p>
            <p><Globe /> admin.internal<br />{{ env.login }}</p>
            <p><SquareTerminal /> {{ env.host }}</p>
            <p><Database /> {{ env.data }}</p>
          </div>
          <small><Server :size="16" /> Example setup on one laptop</small>
        </div>
      </div>
    </section>

    <section class="section authority">
      <div class="wrap chapter">
        <div>
          <p class="eyebrow">Working with AI</p>
          <h2 class="section-title">Hand over the investigation.<br /><em>Keep the keyboard.</em></h2>
          <NuxtLink class="more" to="/ai">How permissions work <ArrowRight :size="17" /></NuxtLink>
        </div>
        <div class="rows">
          <div><h3>Start with the session you already opened.</h3><p>The agent can read terminal output and inspect your private browser page through Asura. Your servers need no Asura software.</p></div>
          <div><h3>Review the change where it will run.</h3><p>In Ask mode, inspect the proposed action and its target. Type into the terminal to take control of input immediately.</p></div>
          <div><h3>Choose who sees the context.</h3><p>Connect your own provider, run a local model with Ollama or use another agent over MCP. Every panel works without AI too.</p></div>
        </div>
      </div>
    </section>

    <section class="wrap finish">
      <p class="eyebrow">Your first session</p>
      <h2 class="section-title">Start with one server.</h2>
      <p class="section-lede">Open its localhost beside an SSH terminal and watch the request arrive in the logs. You’ll need a test host with forwarding enabled and a running web service.</p>
      <NuxtLink class="btn btn--primary" to="/start">Download and connect <ArrowRight :size="16" /></NuxtLink>
    </section>
  </main>
</template>

<style scoped>
.intro { position: relative; }
.jobs { padding-block: clamp(64px, 8vw, 116px); }
.jobs h2 { margin-bottom: 40px; }
.jobs a { display: grid; grid-template-columns: 48px 1fr 35% auto; align-items: center; border-top: 1px solid var(--line); padding-block: 26px; gap: 14px; text-decoration: none; }
.jobs a:last-child { border-bottom: 1px solid var(--line); }
.jobs span { font: 14px var(--mono); color: var(--accent); }
.jobs h3 { font: 480 clamp(26px, 2.65vw, 38px)/1.1 var(--serif); letter-spacing: -.04em; }
.jobs small { font-size: 15px; color: var(--muted); }
.jobs a:hover, .more:hover { color: var(--accent); }
.context { display: grid; grid-template-columns: 40% minmax(0,1fr); align-items: center; gap: 7%; }
.routes { display: grid; grid-template-columns: repeat(2,minmax(0,1fr)); gap: 16px; }
.routes div { border: 1px solid var(--line); background: var(--surface); border-radius: 12px; box-shadow: 0 10px 22px -13px #5f3f201c; }
.routes h3, .routes p, .routes small { display: flex; align-items: center; gap: 10px; }
.routes h3 { font-weight: 600; font-size: 18px; background: var(--accent-soft); color: #993009; border-radius: 11px 11px 0 0; padding: 18px 20px; }
.routes div:nth-child(2) h3 { background: #dde8e3; color: #286052; }
.routes p { font: 13px/1.7 var(--mono); border-bottom: 1px solid var(--line-soft); margin-inline: 20px; padding-block: 18px; }
.routes p:last-child { border: 0; }
.routes svg { flex: none; width: 18px; }
.routes small { justify-content: center; grid-column: 1/-1; color: var(--faint); }
.more { margin-top: 30px; }
.authority { background: var(--text); color: var(--bg); }
.authority .eyebrow, .authority .more { color: #fc9b72; }
.authority .chapter .rows p { color: #d2cdc5; }
.authority .rows > * { border-color: #ffffff30; }
.authority .more:hover { color: white; }
.finish { padding-block: 96px; text-align: center; }
.finish :is(h2,.section-lede) { margin-inline: auto; }
.finish .btn { margin-top: 28px; }
@media (max-width: 900px) {
  .context { grid-template-columns: 1fr; gap: 42px; }
  .jobs a { grid-template-columns: 26px 1fr auto; row-gap: 6px; }
  .jobs small { grid-column: 2; font-size: 13px; }
  .jobs svg { grid-column: 3; grid-row: 1; }
}
@media (max-width: 540px) {
  .routes { gap: 8px; }
  .routes h3 { padding: 12px; font-size: 16px; }
  .routes p { display: block; margin-inline: 10px; font-size: clamp(10px, 2.8vw, 13px); overflow-wrap: anywhere; }
  .routes p svg { display: block; margin-bottom: 4px; }
}
.ridge {
  position: absolute;
  z-index: -1;
  top: -84px;
  left: 0;
  width: 100%;
  height: auto;
  mask-image: linear-gradient(black 82%, transparent);
}
.hero { padding: clamp(46px, 4.45vw, 94px) 16px 0; text-align: center; }
h1 { font-size: clamp(60px, 6.55vw, 110px); line-height: .96; font-weight: 490; letter-spacing: -.043em; }
h1 em { font-weight: 410; }
.hero p {
  margin: 20px auto 0;
  color: #494239;
  max-width: 650px;
  font-size: clamp(17px,1.32vw,19px);
  line-height: 1.52;
  text-wrap: balance;
}
.ctas { margin-top: 26px; }
.try { background: #fff9ee85; border-color: #40322550; }
.try:hover { background: #fffaf0; border-color: #40322599; }
.availability { display: flex; align-items: center; justify-content: center; gap: 10px; color: #605648; margin-top: 16px; font-size: 13px; }
i { width: 3px; height: 3px; border-radius: 50%; background: currentColor; }
@media (min-width: 1800px) {
  .ridge { top: calc(751px - 49vw); }
}
@media (max-width: 1100px) {
  .landscape { isolation: isolate; background: linear-gradient(#fbefdd, var(--bg) 75%); }
  .ridge { top: 16px; mask-image: linear-gradient(transparent, black 14% 80%, transparent); }
  .hero p { width: 56%; }
}
@media (max-width: 820px) {
  .ridge { top: auto; bottom: -32vw; }
  .hero { padding-top: 44px; }
  h1 { font-size: clamp(33px,10.5vw,68px); }
  .hero p { width: 90%; font-size: 16px; max-width: 460px; }
  .ctas { gap: 8px; }
  .try { padding: 11px 14px; }
  .availability { font-size: 12px; }
}
@media (max-width: 600px) {
  .ridge { top: auto; bottom: -49vw; }
  .hero { padding-top: 34px; }
  .hero p { width: 100%; margin-top: 14px; }
  .ctas { margin-top: 20px; }
  .availability { margin-top: 12px; gap: 7px; }
  .chip { display: none; }
  .ctas :deep(.btn) { font-size: 14px; }
}
@media (max-width: 360px) {
  .ctas :deep(.btn) { padding-inline: 8px; gap: 5px; font-size: 13px; }
  .availability { font-size: 11px; }
}
</style>
