<script setup lang="ts">
import {
  ArrowRight,
  ArrowUpRight,
  Command,
  Globe,
  HardDrive,
  KeyRound,
  Layers,
  Network,
  PanelsTopLeft,
  RefreshCw,
  ShieldCheck,
  Terminal,
} from '@lucide/vue'
import { platforms } from '~/content/facts'
import { useCases } from '~/content/use-cases'

useSitePage(
  'Terminals, servers, and dev tools in one native app',
  'A fast, native desktop workspace combining Ghostty terminals, an SSH-routed browser, automatic tmux/Screen continuity, SQL & Redis clients, Docker, Kubernetes, per-workspace VPNs, and an optional AI agent. Nothing to install on your servers.',
)

const base = useRuntimeConfig().app.baseURL

const advantages = [
  {
    icon: Terminal,
    title: 'Every tool works over plain SSH',
    before: 'Usually: terminal + SFTP client + SQL GUI + Docker UI + htop scripts',
    text: 'Every panel in Asura has a host selector. Flip a terminal, browser, database, Docker, files, or process monitor from Local to an SSH connection and it works over that session. Nothing to install on your servers.',
  },
  {
    icon: Globe,
    title: 'Browse remote localhost without ssh -L',
    before: 'Usually: juggling local port forwards and hitting port collisions',
    text: 'When a dev server or internal dashboard listens on a remote machine at localhost:3000, point Asura’s built-in Chromium panel at that SSH host and type the address. Traffic and DNS resolve on the server.',
  },
  {
    icon: RefreshCw,
    title: 'Sessions survive sleep, Wi-Fi drops, and restarts',
    before: 'Usually: broken SSH pipes killing compiles, deploys, and log tails',
    text: 'Remote terminals run inside managed tmux or GNU Screen sessions already on the server. Close the lid, switch networks, or restart Asura — your jobs keep running and reattach automatically with scrollback intact.',
  },
  {
    icon: Network,
    title: 'Separate VPNs and VMs per workspace',
    before: 'Usually: switching system-wide VPNs and leaking state between clients',
    text: 'Put one workspace on WireGuard, another on Tailscale or Cisco AnyConnect, at the same time — without touching your laptop’s routing table. On macOS 26+, run a workspace in its own persistent Linux VM.',
  },
]

const continuityTab = ref<'palette' | 'screens'>('palette')
const continuityShots = {
  palette: {
    shot: 'overlay-command-palette.webp',
    alt: 'Asura command palette searching panels, connections, saved screens, workspaces, and recent sessions',
    caption: 'Jump to any panel, SSH host, saved screen, or running session from the keyboard — or drop a Quick Terminal over any app.',
  },
  screens: {
    shot: 'settings-workspaces.webp',
    alt: 'Asura Workspaces and Screens settings listing named workspaces, restore sessions on start, and saved multi-panel layouts',
    caption: 'Restore open sessions on launch, reopen closed tabs, and save multi-panel screens per project or service.',
  },
} as const

const isolationTab = ref<'network' | 'vm'>('network')
const isolationShots = {
  network: {
    shot: 'settings-networking.webp',
    alt: 'Asura Networking settings with WireGuard, Tailscale, Cisco AnyConnect, OpenVPN, and proxy routes plus kill switch',
    caption: 'Userspace tunnels per workspace with a kill switch — your other apps stay on your host network.',
  },
  vm: {
    shot: 'settings-workspace-editor-isolated.webp',
    alt: 'Asura workspace editor showing the Isolate workspace switch, ubuntu:24.04 image, and explicit host folder mounts',
    caption: `Persistent Linux VM isolation on ${platforms.isolation}: own kernel, filesystem, and network namespace.`,
  },
} as const

const faqs = [
  {
    q: 'Do I have to install anything on my servers?',
    a: 'No. Everything remote runs over standard SSH and SFTP. Session continuity uses the tmux or GNU Screen already on the server, process and resource monitors read via plain SSH commands, and the agent drives a normal PTY. No daemon, no sidecar, no extra open ports.',
  },
  {
    q: 'How does session continuity work when my Wi-Fi drops?',
    a: 'When continuity is enabled on a host, Asura attaches remote shells to managed asura-* tmux or GNU Screen sessions on the server. If your laptop sleeps, switches networks, or restarts, the remote process keeps running and reattaches with scrollback intact. If neither tmux nor Screen is available, Asura falls back cleanly to a plain SSH session.',
  },
  {
    q: 'Why use Asura instead of Ghostty + Chrome + TablePlus + Lens + Claude Code?',
    a: 'You don’t have to re-assemble your environment every time you connect to a server or switch clients. One SSH connection feeds your terminal, private browser, database client, files, and process monitor together; saved screens reopen the whole setup in one click; and per-workspace VPNs keep client networks and cookies completely separate.',
  },
  {
    q: 'Can I use Asura without AI?',
    a: 'Yes. Every panel — terminals, SSH-routed browser, 11 database engines, Redis, Docker, Kubernetes, Git, files, monitoring, session continuity, and per-workspace VPNs — works fully without any AI provider configured.',
  },
  {
    q: 'Which platforms are supported right now?',
    a: `Asura is in early alpha with signed, notarized builds for ${platforms.shipped}, plus unsigned builds (.deb, .rpm, AppImage, .tar.gz) for ${platforms.linux}. On Linux, Docker is currently read-only, while Git and VM isolation are macOS-only (VM isolation requires ${platforms.isolation}). ${platforms.upcoming}.`,
  },
]
</script>

<template>
  <main>
    <div class="landscape">
      <div class="intro">
        <img
          class="ridge"
          :src="`${base}ridge.webp`"
          alt=""
          fetchpriority="high"
          width="1774"
          height="887"
        />
        <section class="hero">
          <h1>Terminals, servers, and data<br /><em>in one native window.</em></h1>
          <p>
            Ghostty terminals with automatic reconnects, an SSH-routed browser, SQL &amp; Redis
            clients, Docker, Kubernetes, per-workspace VPNs, and an optional AI agent — built
            natively with nothing to install on your servers.
          </p>
          <div class="ctas">
            <DownloadButton />
            <a class="btn secondary" href="#panels">
              <Layers :size="15" aria-hidden="true" /> See all 10 panels
            </a>
          </div>
          <div class="availability">
            <span>Open source (AGPL-3.0)</span>
            <i aria-hidden="true" />
            <span>Early alpha</span>
            <i aria-hidden="true" />
            <span>macOS<span class="chip"> (Apple silicon)</span> &amp; Linux</span>
            <i class="chip" aria-hidden="true" />
            <span class="chip">No Electron</span>
          </div>
        </section>
      </div>

      <HeroShowcase />
    </div>

    <!-- Why switch -->
    <section id="why" class="section section--flush">
      <div class="wrap">
        <p class="eyebrow">Why Asura</p>
        <h2 class="section-title">One app instead of six tools and a fragile VPN.</h2>
        <p class="section-lede">
          Working on remote servers usually means gluing together a terminal, manual port forwards,
          a database GUI, an SFTP client, a cluster dashboard, and a system-wide VPN. Asura wires
          them together from the start.
        </p>

        <div class="why-grid">
          <article v-for="item in advantages" :key="item.title" class="why-card">
            <div class="why-card__icon">
              <component :is="item.icon" :size="20" aria-hidden="true" />
            </div>
            <h3>{{ item.title }}</h3>
            <p class="why-card__before">{{ item.before }}</p>
            <p class="why-card__text">{{ item.text }}</p>
          </article>
        </div>

        <p class="engineering-strip">
          Built natively with <strong>.NET 10</strong>, <strong>Avalonia</strong>,
          <strong>libghostty-vt</strong>, and <strong>Chromium</strong> — no Electron, no Node
          sidecar, no telemetry, OS Keychain secrets, encrypted local storage,
          <strong>AGPL-3.0-only</strong>.
        </p>
      </div>
    </section>

    <!-- Real-world use cases (also ad landing entry points) -->
    <section id="use-cases" class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">Who it’s built for</p>
        <h2 class="section-title">Real-world setups you can switch to today.</h2>
        <p class="section-lede">
          Whether you manage Linux servers over SSH, run Kubernetes clusters, juggle client VPNs, or
          build full-stack apps locally — see how Asura fits your day-to-day work.
        </p>

        <div class="uc-grid">
          <NuxtLink
            v-for="uc in useCases"
            :key="uc.slug"
            :to="`/for/${uc.slug}`"
            class="uc-card"
          >
            <div class="uc-card__top">
              <span class="uc-card__aud">{{ uc.audience }}</span>
              <ArrowUpRight :size="18" aria-hidden="true" />
            </div>
            <h3>{{ uc.label }}</h3>
            <p class="uc-card__summary">{{ uc.summary }}</p>
            <span class="uc-card__stack">{{ uc.stack }}</span>
          </NuxtLink>
        </div>
      </div>
    </section>

    <!-- All 10 panels -->
    <section id="panels" class="section">
      <div class="wrap">
        <div class="panels-head">
          <div>
            <p class="eyebrow">Built-in panels</p>
            <h2 class="section-title">Ten native tools. One host selector.</h2>
            <p class="section-lede">
              Dock, split, and save any arrangement as a screen you can reopen in one click. Point
              any panel at your local machine or an SSH server.
            </p>
          </div>
          <NuxtLink class="more" to="/workspace">
            Full stack &amp; platform support <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>

        <PanelTour initial="database" />
      </div>
    </section>

    <!-- Session continuity & daily flow -->
    <section id="continuity" class="section section--alt">
      <div class="wrap split-feature split-feature--flip">
        <div class="split-feature__copy">
          <p class="eyebrow">Session continuity</p>
          <h2 class="section-title">Close the lid.<br /><em>The build keeps running.</em></h2>
          <p class="section-lede">
            Remote terminals stay alive inside the <code>tmux</code> or GNU Screen already on your
            server — drop Wi-Fi, switch networks, or restart Asura, and pick up right where you
            left off with scrollback intact.
          </p>

          <ul class="feature-points">
            <li>
              <strong>Automatic SSH reconnects:</strong> Managed <code>asura-*</code> sessions stay
              separate from your other tmux sessions and fall back cleanly to plain SSH when neither
              tmux nor Screen is present.
            </li>
            <li>
              <strong>Saved screens &amp; session restore:</strong> Reopen a full terminal, browser,
              SQL, and log layout in one click. Closed tabs reopen and crash recovery restores your
              workspace.
            </li>
            <li>
              <strong>Command palette &amp; global Quick Terminal:</strong> Search every command,
              connection, saved screen, and recent session — or drop a shell over any app with a
              global hotkey (macOS &amp; Linux X11).
            </li>
          </ul>

          <NuxtLink class="more" to="/for/remote-servers">
            See SSH &amp; continuity examples <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>

        <div class="split-feature__visual">
          <div class="seg" role="tablist" aria-label="Session continuity views">
            <button
              type="button"
              role="tab"
              :aria-selected="continuityTab === 'palette'"
              :class="{ on: continuityTab === 'palette' }"
              @click="continuityTab = 'palette'"
            >
              <Command :size="15" aria-hidden="true" /> Command palette
            </button>
            <button
              type="button"
              role="tab"
              :aria-selected="continuityTab === 'screens'"
              :class="{ on: continuityTab === 'screens' }"
              @click="continuityTab = 'screens'"
            >
              <PanelsTopLeft :size="15" aria-hidden="true" /> Saved screens
            </button>
          </div>

          <a
            class="shot split-feature__shot"
            :href="`${base}shots/${continuityShots[continuityTab].shot}`"
            target="_blank"
            rel="noopener"
          >
            <img
              :src="`${base}shots/${continuityShots[continuityTab].shot}`"
              :alt="continuityShots[continuityTab].alt"
              width="1760"
              height="1100"
            />
          </a>
          <p class="split-feature__caption">{{ continuityShots[continuityTab].caption }}</p>
        </div>
      </div>
    </section>

    <!-- Per-workspace networking & VM isolation -->
    <section id="networking" class="section">
      <div class="wrap split-feature">
        <div class="split-feature__copy">
          <p class="eyebrow">Networking &amp; isolation</p>
          <h2 class="section-title">Two VPNs. One laptop.<br /><em>Zero conflicts.</em></h2>
          <p class="section-lede">
            Keep work, personal, staging, and client environments open at the same time — each with
            its own tabs, encrypted browser cookies, and userspace network route.
          </p>

          <ul class="feature-points">
            <li>
              <strong>Per-workspace VPNs:</strong> Assign WireGuard, OpenVPN, Cisco AnyConnect, a
              Tailscale exit node, or a SOCKS5/HTTP proxy per workspace. Your host routing table and
              other apps stay untouched.
            </li>
            <li>
              <strong>Built-in kill switch:</strong> If a tunnel drops, routed workspace traffic
              stops instead of silently falling back to your direct connection.
            </li>
            <li>
              <strong>Optional Linux VM isolation:</strong> On {{ platforms.isolation }}, flip one
              switch to run a workspace inside its own persistent Linux VM with only the host
              folders you explicitly mount.
            </li>
          </ul>

          <NuxtLink class="more" to="/for/client-work">
            See multi-client VPN &amp; VM examples <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>

        <div class="split-feature__visual">
          <div class="seg" role="tablist" aria-label="Workspace isolation views">
            <button
              type="button"
              role="tab"
              :aria-selected="isolationTab === 'network'"
              :class="{ on: isolationTab === 'network' }"
              @click="isolationTab = 'network'"
            >
              <Network :size="15" aria-hidden="true" /> Per-workspace VPNs
            </button>
            <button
              type="button"
              role="tab"
              :aria-selected="isolationTab === 'vm'"
              :class="{ on: isolationTab === 'vm' }"
              @click="isolationTab = 'vm'"
            >
              <HardDrive :size="15" aria-hidden="true" /> Isolated Linux VM
            </button>
          </div>

          <a
            class="shot split-feature__shot"
            :href="`${base}shots/${isolationShots[isolationTab].shot}`"
            target="_blank"
            rel="noopener"
          >
            <img
              :src="`${base}shots/${isolationShots[isolationTab].shot}`"
              :alt="isolationShots[isolationTab].alt"
              width="1760"
              height="1100"
            />
          </a>
          <p class="split-feature__caption">{{ isolationShots[isolationTab].caption }}</p>
        </div>
      </div>
    </section>

    <!-- Optional AI agent -->
    <section id="agent" class="section authority">
      <div class="wrap">
        <div class="authority__head">
          <div>
            <p class="eyebrow">Optional AI agent</p>
            <h2 class="section-title">An agent inside your tools.<br /><em>Never behind your back.</em></h2>
          </div>
          <p class="authority__lede">
            Unlike editor sidebars that only see local files, Asura’s in-process agent works inside
            the terminals, SSH-routed browsers, databases, and clusters you already have open —
            under strict permission gates.
          </p>
        </div>

        <div class="authority__grid">
          <figure class="authority__figure">
            <a
              class="shot authority__shot"
              :href="`${base}shots/workspace-kubernetes-agent.webp`"
              target="_blank"
              rel="noopener"
            >
              <img
                :src="`${base}shots/workspace-kubernetes-agent.webp`"
                alt="Asura Kubernetes panel next to the AI Agent proposing a deployment scale from 2 to 3 replicas with Deny and Approve Once buttons"
                width="1760"
                height="1100"
              />
            </a>
            <figcaption>
              Real approval card in Ask mode: the exact target and diff wait for your click, and
              secrets stay hidden from the model by default.
            </figcaption>
          </figure>

          <div class="rows authority__rows">
            <div>
              <h3><Terminal :size="18" aria-hidden="true" /> Zero footprint on remote servers</h3>
              <p>
                The agent runs locally inside Asura and works over plain SSH. It sends real
                keystrokes — so it can handle interactive prompts, <code>vim</code>, and TUIs — and
                inspects private web pages through your SSH-routed browser.
              </p>
            </div>
            <div>
              <h3><ShieldCheck :size="18" aria-hidden="true" /> Ask before changing state</h3>
              <p>
                Commands, file edits, SQL writes, and Kubernetes changes wait for your approval in
                Ask mode. Kubernetes and desktop actions start turned off. Press any key in a
                terminal to take back input control instantly.
              </p>
            </div>
            <div>
              <h3><KeyRound :size="18" aria-hidden="true" /> Your keys, your model, or off</h3>
              <p>
                Credentials stay in macOS Keychain or Linux Secret Service — never handed raw to a
                model. Bring Anthropic, OpenAI, Ollama, OpenRouter, or GitHub Copilot, connect
                external agents over localhost MCP, or leave AI turned off.
              </p>
            </div>
            <div class="authority__cta">
              <NuxtLink class="more" to="/ai">
                How permissions, secrets, and MCP work <ArrowRight :size="17" aria-hidden="true" />
              </NuxtLink>
            </div>
          </div>
        </div>
      </div>
    </section>

    <DownloadSection heading-tag="h2" />

    <FaqList :faqs="faqs" title="Common questions" />
  </main>
</template>

<style scoped>
.intro { position: relative; }

.ridge {
  position: absolute;
  z-index: -1;
  top: -84px;
  left: 0;
  width: 100%;
  height: auto;
  mask-image: linear-gradient(black 82%, transparent);
}

.hero {
  padding: clamp(44px, 4.2vw, 88px) 16px 0;
  text-align: center;
}

h1 {
  font-size: clamp(38px, 5.15vw, 82px);
  line-height: 1.01;
  font-weight: 490;
  letter-spacing: -0.04em;
  margin-inline: auto;
}

h1 em { font-weight: 410; }

.hero p {
  margin: 22px auto 0;
  color: #463f36;
  max-width: 660px;
  font-size: clamp(16.5px, 1.28vw, 19px);
  line-height: 1.54;
  text-wrap: balance;
}

.ctas { margin-top: 28px; }

.secondary {
  background: rgba(255, 250, 240, 0.82);
  border-color: rgba(64, 50, 37, 0.34);
}

.secondary:hover {
  background: #fffaf0;
  border-color: rgba(64, 50, 37, 0.6);
}

.availability {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex-wrap: wrap;
  gap: 10px;
  color: #4b4338;
  margin: 18px auto 0;
  padding: 6px 15px;
  border-radius: 999px;
  background: rgba(252, 249, 242, 0.84);
  backdrop-filter: blur(6px);
  font-size: 13px;
}

.availability i {
  width: 3px;
  height: 3px;
  border-radius: 50%;
  background: currentColor;
}

/* Why switch */
.why-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 20px;
  margin-top: 44px;
}

.why-card {
  background: var(--surface);
  border: 1px solid var(--line-soft);
  border-radius: var(--radius);
  padding: 28px 30px;
  display: flex;
  flex-direction: column;
  gap: 10px;
  box-shadow: 0 12px 28px -22px rgba(45, 31, 14, 0.28);
}

.why-card__icon {
  width: 38px;
  height: 38px;
  border-radius: 9px;
  background: var(--accent-soft);
  color: var(--accent);
  display: grid;
  place-items: center;
  margin-bottom: 4px;
}

.why-card h3 {
  font-size: 21px;
  letter-spacing: -0.02em;
}

.why-card__before {
  font-family: var(--mono);
  font-size: 12px;
  color: var(--faint);
  padding-bottom: 10px;
  border-bottom: 1px solid var(--line-soft);
}

.why-card__text {
  color: var(--muted);
  font-size: 15.5px;
  line-height: 1.6;
}

.engineering-strip {
  margin-top: 26px;
  padding: 16px 22px;
  border-radius: 10px;
  background: var(--bg-alt);
  border: 1px solid var(--line-soft);
  color: var(--muted);
  font-size: 14.5px;
  line-height: 1.55;
}

.engineering-strip strong {
  color: var(--text);
  font-weight: 600;
}

/* Real-world use cases */
.uc-grid {
  display: grid;
  grid-template-columns: repeat(6, minmax(0, 1fr));
  gap: 18px;
  margin-top: 40px;
}

.uc-card {
  grid-column: span 2;
  background: var(--surface);
  border: 1px solid var(--line-soft);
  border-radius: var(--radius);
  padding: 24px 26px;
  text-decoration: none;
  display: flex;
  flex-direction: column;
  gap: 10px;
  transition: border-color 0.15s ease, transform 0.15s ease, box-shadow 0.15s ease;
}

.uc-card:nth-child(4),
.uc-card:nth-child(5) {
  grid-column: span 3;
}

.uc-card:hover {
  border-color: var(--accent);
  transform: translateY(-2px);
  box-shadow: 0 14px 30px -20px rgba(45, 31, 14, 0.35);
}

.uc-card__top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.uc-card__top svg {
  color: var(--faint);
  flex: none;
  transition: color 0.15s ease, transform 0.15s ease;
}

.uc-card:hover .uc-card__top svg {
  color: var(--accent);
  transform: translate(2px, -2px);
}

.uc-card__aud {
  font-family: var(--mono);
  font-size: 11px;
  letter-spacing: 0.09em;
  text-transform: uppercase;
  color: var(--accent);
}

.uc-card h3 {
  font-size: 22px;
  letter-spacing: -0.02em;
}

.uc-card__summary {
  color: var(--muted);
  font-size: 14.5px;
  line-height: 1.58;
}

.uc-card__stack {
  margin-top: auto;
  padding-top: 12px;
  border-top: 1px solid var(--line-soft);
  font-family: var(--mono);
  font-size: 11.5px;
  color: var(--faint);
}

/* Panels */
.panels-head {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 24px;
  flex-wrap: wrap;
  margin-bottom: 34px;
}

/* Split feature sections (Continuity & Networking) */
.split-feature {
  display: grid;
  grid-template-columns: minmax(0, 42%) minmax(0, 1fr);
  gap: 6%;
  align-items: start;
}

.split-feature--flip {
  grid-template-columns: minmax(0, 1fr) minmax(0, 42%);
}

.split-feature--flip .split-feature__copy {
  order: 2;
}

.split-feature--flip .split-feature__visual {
  order: 1;
}

.feature-points {
  margin: 26px 0 30px;
  padding: 0;
  list-style: none;
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.feature-points li {
  color: var(--muted);
  font-size: 15.5px;
  line-height: 1.58;
  padding-left: 16px;
  border-left: 2px solid var(--line);
}

.feature-points strong {
  color: var(--text);
}

.seg {
  display: inline-flex;
  flex-wrap: wrap;
  max-width: 100%;
  gap: 6px;
  padding: 4px;
  background: var(--bg-alt);
  border: 1px solid var(--line-soft);
  border-radius: 10px;
  margin-bottom: 16px;
}

.section--alt .seg {
  background: var(--surface-2);
}

.seg button {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  border: 0;
  background: transparent;
  color: var(--muted);
  font-size: 13.5px;
  font-weight: 550;
  padding: 8px 14px;
  border-radius: 7px;
  transition: background 0.15s ease, color 0.15s ease;
}

.seg button:hover {
  color: var(--text);
}

.seg button.on {
  background: var(--surface);
  color: var(--text);
  box-shadow: 0 1px 3px rgba(32, 30, 27, 0.12);
}

.split-feature__shot {
  display: block;
  cursor: zoom-in;
}

.split-feature__caption {
  margin-top: 12px;
  font-size: 14px;
  color: var(--faint);
}

/* Dark AI section */
.authority {
  background: #1a1816;
  color: var(--bg);
  border-top-color: #2c2824;
}

.authority .eyebrow,
.authority .more {
  color: #fc9b72;
}

.authority .more:hover {
  color: #ffffff;
}

.authority__head {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 42%);
  gap: 40px;
  align-items: end;
  margin-bottom: 48px;
}

.authority__lede {
  color: #cfc9c0;
  font-size: 16.5px;
  line-height: 1.6;
}

.authority__grid {
  display: grid;
  grid-template-columns: minmax(0, 56%) minmax(0, 1fr);
  gap: 44px;
  align-items: start;
}

.authority__figure {
  margin: 0;
}

.authority__shot {
  display: block;
  cursor: zoom-in;
  border-color: #3a3530;
  box-shadow: 0 28px 60px -24px rgba(0, 0, 0, 0.7);
}

.authority__figure figcaption {
  margin-top: 14px;
  font-size: 14px;
  color: #b4ada3;
}

.authority__rows > * {
  border-color: rgba(255, 255, 255, 0.16);
}

.authority__rows h3 {
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 19px;
  margin-bottom: 8px;
  color: #faf7f0;
}

.authority__rows h3 svg {
  color: #fc9b72;
  flex: none;
}

.authority__rows p {
  color: #cfc9c0;
  font-size: 15px;
  line-height: 1.6;
}

.authority__rows code {
  background: rgba(255, 255, 255, 0.1);
  border-color: rgba(255, 255, 255, 0.14);
  color: #faf7f0;
}

.authority__cta {
  padding-top: 22px;
}

@media (min-width: 1800px) {
  .ridge { top: calc(751px - 49vw); }
}

@media (max-width: 1100px) {
  .landscape { isolation: isolate; background: linear-gradient(#fbefdd, var(--bg) 75%); }
  .ridge { top: 16px; mask-image: linear-gradient(transparent, black 14% 80%, transparent); }
}

@media (max-width: 960px) {
  .why-grid,
  .split-feature,
  .split-feature--flip,
  .authority__head,
  .authority__grid {
    grid-template-columns: minmax(0, 1fr);
    gap: 28px;
  }

  .split-feature--flip .split-feature__copy,
  .split-feature--flip .split-feature__visual {
    order: initial;
  }

  .uc-grid {
    grid-template-columns: minmax(0, 1fr);
  }

  .uc-card,
  .uc-card:nth-child(4),
  .uc-card:nth-child(5) {
    grid-column: span 1;
  }
}

@media (max-width: 820px) {
  .ridge { top: auto; bottom: -26vw; }
  .hero { padding-top: 38px; }
  h1 { font-size: clamp(34px, 9.6vw, 64px); }
  .hero p { width: 92%; font-size: 16px; }
  .why-card { padding: 22px; }
}

@media (max-width: 600px) {
  .ridge { top: auto; bottom: -40vw; }
  .hero { padding-top: 30px; }
  .hero p { width: 100%; margin-top: 14px; }
  .ctas { margin-top: 20px; gap: 8px; }
  .chip { display: none; }
  .ctas :deep(.btn) { font-size: 14px; }
}
</style>
