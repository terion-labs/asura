<script setup lang="ts">
import { ArrowRight } from '@lucide/vue'
import { databases, fileProviders, networkRoutes, platforms, repoUrl } from '~/content/facts'

useSitePage(
  'Workspace, panels, continuity, and isolation',
  'Explore Asura’s 10 native panels, automatic tmux/Screen session continuity, saved workspace layouts, per-workspace VPNs, persistent Linux VM isolation, encryption at rest, and supported databases and protocols.',
)

const base = useRuntimeConfig().app.baseURL

const boundaries = [
  {
    title: 'Per-panel SSH tunnel',
    shot: 'workspace-browser-remote',
    alt: 'Embedded Chromium browser panel pointed at production-api over SSH loading localhost:3000',
    text: 'Select an SSH connection in the Browser panel to open remote localhost ports or internal hostnames directly. Other panels keep using your local network.',
  },
  {
    title: 'Per-workspace VPN or proxy',
    shot: 'settings-networking',
    alt: 'Networking settings with WireGuard, Tailscale, AnyConnect, OpenVPN, and proxy routes',
    text: 'Assign WireGuard, OpenVPN, Cisco AnyConnect, Tailscale, or a proxy to a workspace. Traffic runs in userspace without changing your host routing table, backed by a kill switch.',
  },
  {
    title: 'Isolated persistent Linux VM',
    shot: 'settings-workspace-editor-isolated',
    alt: 'Workspace editor showing Isolate workspace enabled with ubuntu:24.04 and mounted host folders',
    text: `On ${platforms.isolation}, run the entire workspace inside its own lightweight Linux VM (ubuntu:24.04 or any bootable OCI image) with only the host folders you mount.`,
  },
]
</script>

<template>
  <main>
    <div class="wrap page-title">
      <p class="eyebrow">Workspace</p>
      <h1>Every environment.<br /><em>Saved, continuous, isolated.</em></h1>
      <p class="section-lede">
        Organize work into separate workspaces — each with its own split layouts, persistent SSH
        sessions, encrypted browser cookies, network route, and optional Linux VM.
      </p>
      <NuxtLink class="btn btn--primary" to="/start#download">
        Download Asura <ArrowRight :size="17" aria-hidden="true" />
      </NuxtLink>
    </div>

    <section id="panels" class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">Built-in panels</p>
        <h2 class="section-title">Ten native tools in one window.</h2>
        <p class="section-lede">
          Switch tabs below to inspect every built-in panel. Click any screenshot to open it at full
          resolution.
        </p>
        <PanelTour />
      </div>
    </section>

    <section id="continuity" class="wrap section">
      <div class="workspace-split">
        <div>
          <p class="eyebrow">Session continuity</p>
          <h2 class="section-title">Close the lid. The build keeps running.</h2>
          <p class="section-lede">
            Your remote work shouldn’t die because you switched Wi-Fi networks, slept your laptop,
            or restarted your terminal.
          </p>
          <div class="rows persistence-rows">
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
        </div>
        <div class="workspace-shots">
          <figure class="workspace-shot">
            <a
              class="shot"
              :href="`${base}shots/overlay-command-palette.webp`"
              target="_blank"
              rel="noopener"
            >
              <img
                :src="`${base}shots/overlay-command-palette.webp`"
                width="1760"
                height="1100"
                alt="Asura command palette searching commands, connections, saved screens, workspaces, and sessions"
              />
            </a>
            <figcaption>Command palette reaching every panel, SSH connection, saved screen, and recent session.</figcaption>
          </figure>
          <figure class="workspace-shot">
            <a
              class="shot"
              :href="`${base}shots/settings-workspaces.webp`"
              target="_blank"
              rel="noopener"
            >
              <img
                :src="`${base}shots/settings-workspaces.webp`"
                width="1760"
                height="1100"
                alt="Asura Workspaces and Screens settings showing named workspaces and saved multi-panel layouts"
              />
            </a>
            <figcaption>Restore sessions on start, color-coded workspaces, and saved multi-panel screens.</figcaption>
          </figure>
        </div>
      </div>
    </section>

    <section id="isolation" class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">Networking &amp; isolation</p>
        <h2 class="section-title">Choose the exact boundary you need.</h2>
        <p class="section-lede">
          Route a single browser panel over SSH, put an entire workspace on its own userspace VPN,
          or lock everything inside a persistent Linux VM.
        </p>
        <div class="boundaries">
          <article v-for="item in boundaries" :key="item.shot">
            <a
              class="shot"
              :href="`${base}shots/${item.shot}.webp`"
              target="_blank"
              rel="noopener"
            >
              <img
                :src="`${base}shots/${item.shot}.webp`"
                width="1760"
                height="1100"
                :alt="item.alt"
              />
            </a>
            <h3>{{ item.title }}</h3>
            <p>{{ item.text }}</p>
          </article>
        </div>
      </div>
    </section>

    <section id="security" class="wrap section chapter">
      <div>
        <p class="eyebrow">Security</p>
        <h2 class="section-title">Encrypted locally. Open source.</h2>
        <p class="section-lede">
          No cloud account required, no telemetry, and full source code available under
          AGPL-3.0-only.
        </p>
      </div>
      <div class="rows">
        <div>
          <h3>OS Keychain &amp; Secret Service</h3>
          <p>
            SSH passphrases, database passwords, VPN configs, and API keys live in macOS Keychain or
            Linux Secret Service — never stored in plaintext config files.
          </p>
        </div>
        <div>
          <h3>Encrypted local databases</h3>
          <p>
            Connection profiles, session history, and workspace browser profiles are encrypted at
            rest. Optional startup PIN protection wraps keys with 600,000 rounds of PBKDF2 and
            persistent guessing backoff.
          </p>
        </div>
        <div>
          <h3>Auditable codebase</h3>
          <p>
            Inspect how Asura handles sessions, tunnels, and credentials directly in the repository.
          </p>
          <a class="more" :href="repoUrl">Read the source on GitHub <ArrowRight :size="17" aria-hidden="true" /></a>
        </div>
      </div>
    </section>

    <section id="stack" class="section section--alt">
      <div class="wrap chapter">
        <div>
          <p class="eyebrow">Compatibility</p>
          <h2 class="section-title">Supported stack &amp; platforms.</h2>
        </div>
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
              updates; VM isolation needs {{ platforms.isolation }}).<br />
              <strong>Linux:</strong> {{ platforms.linux }} (unsigned early alpha; Docker panel is
              currently read-only, Git panel and VM isolation are macOS-only).<br />
              <strong>Windows:</strong> {{ platforms.upcoming }}.
            </p>
            <NuxtLink class="more" to="/start#download">
              Download for your platform <ArrowRight :size="17" aria-hidden="true" />
            </NuxtLink>
          </div>
        </div>
      </div>
    </section>
  </main>
</template>

<style scoped>
.tour { margin-top: 34px; }

.workspace-split {
  display: grid;
  grid-template-columns: minmax(0, 44%) minmax(0, 1fr);
  gap: 6%;
  align-items: start;
}

.persistence-rows { margin-top: 32px; }
.persistence-rows h3 { font-size: 20px; margin-bottom: 8px; }
.persistence-rows p { color: var(--muted); }

.workspace-shots {
  display: flex;
  flex-direction: column;
  gap: 28px;
}

.workspace-shot { margin: 0; }
.workspace-shot figcaption {
  margin-top: 12px;
  font-size: 14px;
  color: var(--faint);
}

.boundaries {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 28px;
  margin-top: 40px;
}

.shot { display: block; cursor: zoom-in; }
.boundaries h3 { font-size: 21px; margin: 22px 0 8px; }
.boundaries p { color: var(--muted); font-size: 15px; }

@media (max-width: 900px) {
  .workspace-split { grid-template-columns: minmax(0, 1fr); gap: 36px; }
  .boundaries { grid-template-columns: minmax(0, 1fr); }
}
</style>
