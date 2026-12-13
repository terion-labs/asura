<script setup lang="ts">
import { ArrowUpRight, Globe, Network, Play, ShieldCheck, Sparkles } from '@lucide/vue'
import { networkRoutes, platforms, providers, repoUrl, siteUrl } from '~/content/facts'

const base = useRuntimeConfig().app.baseURL
const demo = ref<{ start: () => void }>()
const title = 'Asura — The open-source AI workspace for infrastructure'
const description = 'Troubleshoot across SSH, Kubernetes, databases and private dashboards in one native desktop app. Bring your own AI model. No Asura software on your servers.'

useHead({ link: [{ rel: 'canonical', href: `${siteUrl}/` }] })
useSeoMeta({
  title, description,
  ogTitle: title, ogDescription: description, ogType: 'website',
  ogUrl: `${siteUrl}/`, ogSiteName: 'Asura',
  ogImage: `${siteUrl}/share.png`, ogImageWidth: 1200, ogImageHeight: 630,
  ogImageAlt: 'Asura infrastructure workspace with an SSH terminal, private dashboard and AI agent',
  twitterCard: 'summary_large_image', twitterTitle: title,
  twitterDescription: description, twitterImage: `${siteUrl}/share.png`,
})

const workflows = [
  {
    id: 'remote', icon: Globe, title: 'Open a server’s localhost.',
    text: 'Pick an SSH host in the browser panel. Type localhost:3000 and you’ll see the app running on that server. Asura routes the request through SSH, so there’s no port forward to configure by hand.',
    link: '/for/remote-servers', label: 'Explore remote access',
    shot: 'workspace-browser-remote', alt: 'The browser panel showing localhost:3000 on production-api',
  },
  {
    id: 'agent', icon: Sparkles, title: 'Take over with a keystroke.',
    text: 'Ask your model to investigate a failing deploy. It can read logs, inspect the page and propose a command. Review the action in Ask mode. Start typing in its terminal to take control immediately.',
    link: '/for/ai-agent', label: 'See agent permissions',
    shot: 'workspace-agent-approval', alt: 'An agent request waiting for approval to navigate the browser',
  },
  {
    id: 'networking', icon: Network, title: 'Keep two VPNs open at once.',
    text: 'Use WireGuard for staging and Tailscale for your lab. Each workspace can have its own route and browser login. Your other apps keep their usual connection.',
    link: '/for/client-work', label: 'Separate client work',
    shot: 'settings-networking', alt: 'The available VPN and proxy routes in Asura settings',
  },
]

const faqs = [
  {
    q: 'What do I need on the server?',
    a: 'A working SSH login is enough for a shell and a browser routed through that host, provided the server allows TCP forwarding. Asura installs no remote service. Use tmux or GNU Screen on the host if you want a session to survive disconnects.',
  },
  {
    q: 'Can I work without AI?',
    a: `Yes. All panels work on their own. If you want an agent, configure a provider or use a local model with Ollama. Supported options include ${providers.slice(0, -1).join(', ')} and other OpenAI-compatible endpoints. Provider charges may apply.`,
  },
  {
    q: 'What can the agent do without asking?',
    a: 'You set permissions by capability. Ask mode pauses for approval before changes. Auto allows more actions and Full access is time-limited. Kubernetes and desktop control start off. You can also connect an external agent through the optional local MCP server. The same workspace permissions and audit apply.',
  },
  {
    q: 'Where do credentials and model requests go?',
    a: 'Saved credentials use the macOS Keychain or Linux Secret Service. The agent can use a connected session through a handle. Messages, terminal output and other context you share with a model can go to the provider you choose, so review what you share.',
  },
  {
    q: 'Can I isolate an entire workspace?',
    a: `On ${platforms.isolation}, you can run a workspace in its own persistent Linux VM and choose which folders to mount. You can also assign a network route such as ${networkRoutes.join(', ')}. Outside a VM, programs that ignore proxy settings can bypass the workspace route.`,
  },
  {
    q: 'What works on Linux today?',
    a: 'The early Linux build includes terminals, browser, files, databases, Kubernetes and the agent. Docker is read-only. The Git panel and isolated workspaces currently require macOS. Linux needs X11 or XWayland and a session D-Bus.',
  },
]
</script>

<template>
  <div>
    <main>
      <div class="landscape">
        <div class="intro">
          <img class="ridge" :src="`${base}ridge.webp`" alt="" fetchpriority="high" width="1774" height="887" />
          <SiteHeader />
          <section class="hero">
            <h1>Your infrastructure,<br /><em>in one workspace.</em></h1>
            <p>Open private dashboards over SSH. Check Kubernetes logs and databases with your own AI model. Nothing to install on your servers.</p>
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

      <section id="workspaces" class="wrap stories">
        <article v-for="item in workflows" :id="item.id" :key="item.id">
          <div>
            <span v-if="item.id === 'networking'" id="isolation" />
            <component :is="item.icon" class="symbol" :size="32" :stroke-width="1.5" />
            <h2 class="section-title">{{ item.title }}</h2>
            <p class="section-lede">{{ item.text }}</p>
            <NuxtLink :to="item.link">{{ item.label }} <ArrowUpRight :size="17" /></NuxtLink>
          </div>
          <a class="shot" :href="`${base}shots/${item.shot}.webp`" :aria-label="`Enlarge screenshot — ${item.alt}`">
            <img :src="`${base}shots/${item.shot}.webp`" :alt="item.alt" loading="lazy" width="1760" height="1100" />
          </a>
        </article>
      </section>

      <section id="panels" class="section section--alt">
        <div class="wrap">
          <p class="eyebrow">Inside Asura</p>
          <h2 class="section-title">Build your own layout.</h2>
          <p class="section-lede">Split and stack panels, then save the layout. Explore the app screenshots below.</p>
          <PanelTour />
        </div>
      </section>

      <section id="security" class="wrap trust">
        <ShieldCheck :size="34" :stroke-width="1.5" />
        <h2 class="section-title">See what the agent can access.</h2>
        <p class="section-lede">Connect your own tools over MCP, or let another agent work inside Asura. Each tool call goes through the workspace’s permission checks and leaves an audit record.</p>
        <a :href="`${repoUrl}/blob/main/docs/agent-tool-sequences-and-mcp.md`">Read the MCP guide <ArrowUpRight :size="17" /></a>
      </section>
      <FaqList :faqs="faqs" title="Common questions" />
      <DownloadSection />
    </main>
    <SiteFooter />
  </div>
</template>

<style scoped>
.intro { position: relative; }
.landscape { isolation: isolate; }
.ridge {
  position: absolute;
  z-index: -1;
  top: 0;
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
article { display: grid; grid-template-columns: 4fr 6fr; gap: 8%; align-items: center; padding-block: 86px; }
article + article { border-top: 1px solid var(--line); }
article:nth-child(even) { grid-template-columns: 6fr 4fr; }
article:nth-child(even) .shot { order: -1; }
article h2 { font-size: clamp(38px,3.7vw,54px); max-width: 15ch; }
.symbol, .trust > svg { color: var(--accent); margin-bottom: 22px; }
article a:not(.shot), .trust a { display: inline-flex; align-items: center; gap: 5px; margin-top: 24px; font-size: 15px; text-decoration: none; font-weight: 650; }
article a:hover, .trust a:hover { color: var(--accent); }
.shot { cursor: zoom-in; }
.tour { margin-top: 36px; }
.trust { padding-block: 94px; text-align: center; }
.trust :is(h2,p) { margin-inline: auto; }
@media (min-width: 1800px) {
  .ridge { top: calc(835px - 49vw); }
}
@media (max-width: 1100px) {
  .landscape { background: linear-gradient(#fbefdd, var(--bg) 75%); }
  .ridge { top: 100px; mask-image: linear-gradient(transparent, black 14% 80%, transparent); }
  .hero p { width: 56%; }
}
@media (max-width: 820px) {
  article, article:nth-child(even) { grid-template-columns: 1fr; gap: 32px; padding-block: 56px; }
  article:nth-child(even) .shot { order: 0; }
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
