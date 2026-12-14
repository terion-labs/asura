<script setup lang="ts">
import { ArrowRight } from '@lucide/vue'
import { databases, fileProviders, networkRoutes, platforms, repoUrl } from '~/content/facts'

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
</script>

<template>
  <main>
    <div class="wrap page-title">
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
          <SessionContinuity />
          <figure class="workspace-shot">
            <Screenshot
              file="settings-workspaces.webp"
              alt="Asura Workspaces and Screens settings showing named workspaces and saved multi-panel layouts"
            />
            <figcaption>Restore sessions on start, color-coded workspaces, and saved multi-panel screens.</figcaption>
          </figure>
        </div>
      </div>
    </section>

    <section id="isolation" class="section section--alt">
      <div class="wrap">
        <h2 class="section-title">Choose the exact boundary you need.</h2>
        <p class="section-lede">
          Route a single browser panel over SSH, put an entire workspace on its own userspace VPN,
          or lock everything inside a persistent Linux VM.
        </p>
        <div class="boundaries">
          <article v-for="item in boundaries" :key="item.shot">
            <Screenshot
              :file="`${item.shot}.webp`"
              :alt="item.alt"
            />
            <h3>{{ item.title }}</h3>
            <p>{{ item.text }}</p>
          </article>
        </div>
      </div>
    </section>

    <section id="security" class="wrap section chapter" aria-labelledby="security-title">
      <div>
        <h2 id="security-title" class="section-title">How Asura protects your data.</h2>
        <p class="section-lede">
          Open Security &amp; Secrets in Settings to manage encryption, saved credentials,
          session history, and the idle lock. No Asura account required.
        </p>
      </div>
      <div class="rows">
        <div>
          <h3>Encrypted SSH connections</h3>
          <p>
            Asura asks you to review a new or changed host key. Once you trust a server,
            Asura pins its key and checks it on each connection. Panels routed over SSH use
            the encrypted tunnel to that host.
          </p>
        </div>
        <div>
          <h3>Separate keys for settings and previews</h3>
          <p>
            New profiles use separate random keys for the configuration database and the file
            preview cache. Asura encrypts persistent browser profiles when you quit, including
            cookies, site storage, and browsing history. Private profiles are discarded when
            you close the panel.
          </p>
        </div>
        <div>
          <h3>Saved credentials and access logs</h3>
          <p>
            Asura stores SSH passphrases, database passwords, VPN credentials, and API keys
            in macOS Keychain or Linux Secret Service. If the system store is unavailable,
            a new profile can use an encrypted local vault protected by a passphrase.
            Asura logs credential access without recording the secret itself.
          </p>
        </div>
        <div>
          <h3>Startup PIN and idle lock</h3>
          <p>
            With the system vault, you can add a startup PIN. Asura combines it with a secret
            from the vault and runs 600,000 rounds of PBKDF2 to derive a key that protects
            your encryption keys. Repeated wrong guesses trigger longer delays, even after
            a restart. You can also set Asura to lock automatically when idle.
          </p>
          <a class="more" :href="`${repoUrl}/blob/main/src/Asura.Infrastructure/StartupProtectionRuntime.cs`">
            Inspect startup protection on GitHub <ArrowRight :size="17" aria-hidden="true" />
          </a>
        </div>
      </div>
    </section>

    <section id="stack" class="section section--alt">
      <div class="wrap chapter">
        <div>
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

.boundaries h3 { font-size: 21px; margin: 22px 0 8px; }
.boundaries p { color: var(--muted); font-size: 15px; }

@media (max-width: 900px) {
  .workspace-split { grid-template-columns: minmax(0, 1fr); gap: 36px; }
  .boundaries { grid-template-columns: minmax(0, 1fr); }
}
</style>
