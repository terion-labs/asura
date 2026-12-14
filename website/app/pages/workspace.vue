<script setup lang="ts">
import { ArrowRight, Cable, History, Layers, List, LockKeyhole } from '@lucide/vue'
import { databases, fileProviders, networkRoutes, platforms } from '~/content/facts'

useSitePage(
  'Workspace, panels, continuity, and isolation',
  'Explore Asura’s 10 native panels, automatic tmux/Screen session continuity, saved workspace layouts, per-workspace VPNs, persistent Linux VM isolation, encryption at rest, and supported databases and protocols.',
)

const boundaries = [
  {
    title: 'Per-panel SSH tunnel',
    shot: 'workspace-browser-remote',
    alt: 'Embedded Chromium browser panel pointed at production-api over SSH loading localhost:3000',
    text: 'Select an SSH connection in the Browser panel to open remote localhost ports or internal hostnames directly. Other panels keep using your local network.',
  },
  {
    title: 'Per-workspace VPN or proxy',
    shot: 'settings-workspace-editor-networking',
    alt: 'Network settings for the Field workspace with Corporate AnyConnect selected, the kill switch on, and a workspace-only VPN route',
    text: 'Assign WireGuard, OpenVPN, Cisco AnyConnect, Tailscale, or a proxy to a workspace. Traffic runs in userspace without changing your host routing table, backed by a kill switch.',
  },
  {
    title: 'Isolated persistent Linux VM',
    shot: 'settings-workspace-editor-isolated',
    alt: 'Workspace editor showing Isolate workspace enabled with ubuntu:24.04 and mounted host folders',
    text: 'Run the workspace inside its own persistent Linux VM. Choose a bootable OCI image such as ubuntu:24.04 and mount only the folders that project needs.',
  },
]

const topics = [
  { id: 'panels', label: 'Native panels', icon: Layers },
  { id: 'continuity', label: 'Continuity', icon: History },
  { id: 'isolation', label: 'Isolation', icon: Cable },
  { id: 'security', label: 'Local data', icon: LockKeyhole },
  { id: 'stack', label: 'Compatibility', icon: List },
]
</script>

<template>
  <main>
    <PageHero
      art="workspace"
      headline="One workspace"
      emphasis="for each project."
      lede="Save your panel layout, SSH sessions, browser profile, and network route together. Reopen them whenever you switch projects."
    >
      <a class="btn" href="#panels">Explore all 10 panels <ArrowRight :size="17" aria-hidden="true" /></a>
    </PageHero>

    <TopicGuide label="Workspace topics" :topics="topics">
      <section id="panels">
        <h2>Ten native tools in one window.</h2>
        <p>Choose a panel to see it in action. Select any screenshot for a closer look.</p>
        <PanelTour />
      </section>

      <section id="continuity">
        <h2>Close the lid. The build keeps running.</h2>
        <p>
          Keep remote jobs running when you switch Wi-Fi networks, put your laptop to sleep,
          or restart Asura.
        </p>
        <SessionContinuity class="demo" />
        <div class="rows">
          <div>
            <h3>Managed tmux &amp; GNU Screen on the server</h3>
            <p>
              Enable session continuity on an SSH host and Asura runs remote terminals inside
              managed <code>asura-*</code> tmux or Screen sessions already on the box. Reconnect
              later and your running jobs and scrollback reattach automatically — zero server
              daemon required, with a clean fallback to plain SSH if neither is installed.
            </p>
          </div>
          <div>
            <h3>Saved screens, restore on start &amp; crash recovery</h3>
            <p>
              Split terminals, browsers, SQL clients, and logs into named screens and reopen an
              entire environment in one click. Open sessions restore on launch, closed tabs reopen,
              and crash recovery brings your workspace back.
            </p>
          </div>
          <div>
            <h3>Command palette &amp; global Quick Terminal</h3>
            <p>
              Jump to any panel, SSH host, saved screen, or recent session from the keyboard, or
              drop a Quick Terminal over whatever you are doing with a global hotkey (macOS and
              Linux X11).
            </p>
          </div>
          <div>
            <h3>Separate encrypted browser profiles</h3>
            <p>
              Each workspace keeps its own cookies and site storage, so staging, production, and
              multiple client accounts stay signed in side by side with zero bleed.
            </p>
          </div>
        </div>
        <figure>
          <Screenshot
            file="settings-workspaces.webp"
            alt="Asura Workspaces and Screens settings showing named workspaces and saved multi-panel layouts"
          />
          <figcaption>Restore sessions on start, color-coded workspaces, and saved multi-panel screens.</figcaption>
        </figure>
      </section>

      <section id="isolation">
        <h2>Which tools need a private network?</h2>
        <p>
          Route a single browser panel over SSH, give an entire workspace its own VPN,
          or run it inside a persistent Linux VM.
        </p>
        <div class="rows">
          <article v-for="item in boundaries" :key="item.shot">
            <div>
              <h3>{{ item.title }}</h3>
              <p>{{ item.text }}</p>
            </div>
            <Screenshot :file="`${item.shot}.webp`" :alt="item.alt" />
          </article>
        </div>
      </section>

      <section id="security">
        <h2>How is workspace data stored?</h2>
        <p>
          New profiles encrypt settings, cached previews, and saved browser sessions by default.
          Saved credentials live in your vault. You can also set a startup PIN and choose
          how long Asura can sit idle before it locks.
        </p>
        <NuxtLink class="more" to="/security">
          How Asura protects your data <ArrowRight :size="17" aria-hidden="true" />
        </NuxtLink>
      </section>

      <section id="stack">
        <h2>Supported tools and platforms.</h2>
        <div class="rows">
          <div>
            <h3>Databases &amp; caches</h3>
            <p>{{ databases.join(', ') }} — plus a dedicated Redis key, search, TTL, and pub/sub browser.</p>
          </div>
          <div>
            <h3>File protocols</h3>
            <p>Browse, preview, and queue background transfers across {{ fileProviders.join(', ') }}.</p>
          </div>
          <div>
            <h3>Network routes</h3>
            <p>Built-in userspace engines for {{ networkRoutes.join(', ') }}.</p>
          </div>
          <div>
            <h3>Desktop platforms</h3>
            <p>
              <strong>macOS:</strong> {{ platforms.shipped }} (signed &amp; notarized, in-app
              updates).<br />
              <strong>Linux:</strong> {{ platforms.linux }} (unsigned early alpha; Docker panel is
              currently read-only, Git panel currently available on macOS).<br />
              <strong>Windows:</strong> {{ platforms.upcoming }}.
            </p>
            <NuxtLink class="more" to="/start#download">
              Download for your platform <ArrowRight :size="17" aria-hidden="true" />
            </NuxtLink>
          </div>
        </div>
      </section>
    </TopicGuide>
  </main>
</template>

<style scoped>
.tour, .demo, figure { margin: 30px 0 0; }
#security .more { margin-top: 16px; }
figcaption { margin-top: 12px; font-size: 14px; color: var(--faint); }
article {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 28px;
  align-items: center;
}
@media (max-width: 680px) {
  article { grid-template-columns: minmax(0, 1fr); gap: 18px; }
}
</style>
