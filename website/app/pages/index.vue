<script setup lang="ts">
import {
  ArrowRight,
  ArrowUpRight,
  Globe,
  HardDrive,
  KeyRound,
  Layers,
  Network,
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

const advantages = [
  {
    icon: Terminal,
    title: 'Every tool works over plain SSH',
    text: 'Every panel in Asura has a host selector. Flip a terminal, browser, database, Docker, files, or process monitor from Local to an SSH connection and it works over that session. Nothing to install on your servers.',
  },
  {
    icon: Globe,
    title: 'Browse remote localhost without ssh -L',
    text: 'When a dev server or internal dashboard listens on a remote machine at localhost:3000, point Asura’s built-in Chromium panel at that SSH host and type the address. Traffic and DNS resolve on the server.',
  },
  {
    icon: RefreshCw,
    title: 'Sessions survive sleep, Wi-Fi drops, and restarts',
    text: 'Remote terminals run inside managed tmux or GNU Screen sessions already on the server. Close the lid, switch networks, or restart Asura — your jobs keep running and reattach automatically with scrollback intact.',
  },
  {
    icon: Network,
    title: 'Separate VPNs and VMs per workspace',
    text: 'Put one workspace on WireGuard, another on Tailscale or Cisco AnyConnect, at the same time — without touching your laptop’s routing table. You can also run a workspace in its own persistent Linux VM.',
  },
]

const isolationTab = ref<'network' | 'vm'>('network')
const isolationShots = {
  network: {
    shot: 'settings-workspace-editor-networking.webp',
    alt: 'Network settings for the Field workspace with Corporate AnyConnect selected, the kill switch on, and a workspace-only VPN route',
    caption: 'Field uses Corporate AnyConnect. If the tunnel drops, the kill switch blocks routed traffic in this workspace.',
  },
  vm: {
    shot: 'settings-workspace-editor-isolated.webp',
    alt: 'Asura workspace editor showing the Isolate workspace switch, ubuntu:24.04 image, and explicit host folder mounts',
    caption: 'An isolated workspace gets its own kernel, filesystem, and network namespace.',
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
    a: `Asura is in early alpha with signed, notarized builds for ${platforms.shipped}, plus unsigned builds (.deb, .rpm, AppImage, .tar.gz) for ${platforms.linux}. The Linux Docker panel is read-only. The Git panel currently ships on macOS. ${platforms.upcoming}.`,
  },
]
</script>

<template>
  <main>
    <div class="intro">
      <section class="wrap hero">
        <div class="hero-copy">
          <h1>Terminals, servers, and data<br /> in one native window.</h1>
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
        </div>
      </section>
      <HeroShowcase />
    </div>

    <!-- Why switch -->
    <section id="why" class="section section--flush">
      <div class="wrap">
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
            <p class="why-card__text">{{ item.text }}</p>
          </article>
        </div>

        <p class="engineering-strip">
          Built natively with <strong>.NET 10</strong>, <strong>Avalonia</strong>,
          <strong>libghostty-vt</strong>, and <strong>Chromium</strong> — no Electron, no Node
          sidecar, no telemetry, <NuxtLink to="/#security">encrypted local storage</NuxtLink>,
          <strong>AGPL-3.0-only</strong>.
        </p>
      </div>
    </section>

    <!-- Real-world use cases (also ad landing entry points) -->
    <section id="use-cases" class="section section--alt">
      <div class="wrap">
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
            <ArrowUpRight :size="18" aria-hidden="true" />
            <h3>{{ uc.label }}</h3>
            <p class="uc-card__summary">{{ uc.summary }}</p>
          </NuxtLink>
        </div>
      </div>
    </section>

    <!-- All 10 panels -->
    <section id="panels" class="section">
      <div class="wrap">
        <div class="panels-head">
          <div>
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
          </ul>

          <NuxtLink class="more" to="/for/remote-servers">
            See SSH &amp; continuity examples <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>

        <div class="split-feature__visual">
          <SessionContinuity />
        </div>
      </div>
    </section>

    <!-- Per-workspace networking & VM isolation -->
    <section id="networking" class="section">
      <div class="wrap split-feature">
        <div class="split-feature__copy">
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
              <strong>Optional Linux VM isolation:</strong> Run a workspace in its own persistent Linux VM.
              Only the host folders you mount are visible inside it.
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

          <Screenshot
            :file="isolationShots[isolationTab].shot"
            :alt="isolationShots[isolationTab].alt"
          />
          <p class="split-feature__caption">{{ isolationShots[isolationTab].caption }}</p>
        </div>
      </div>
    </section>

    <!-- Optional AI agent -->
    <section id="agent" class="section authority">
      <div class="wrap">
        <div class="authority__head">
          <div>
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
            <Screenshot
              class="authority__shot"
              file="workspace-kubernetes-agent.webp"
              alt="Asura Kubernetes panel next to the AI Agent proposing a deployment scale from 2 to 3 replicas with Deny and Approve Once buttons"
            />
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
                The agent uses session handles to work with your saved connections. Bring Anthropic, OpenAI, Ollama, OpenRouter, or GitHub Copilot, connect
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

    <section id="security" class="section" aria-labelledby="security-title">
      <div class="wrap split-feature security">
        <div>
          <h2 id="security-title" class="section-title">Security beyond<br /><em>the SSH tunnel.</em></h2>
          <p class="section-lede">
            SSH encrypts traffic to your server. Asura also protects what stays on your laptop.
          </p>
          <ul class="feature-points">
            <li>
              <strong>Encryption at rest.</strong> New profiles encrypt connection settings,
              cached file previews, and saved browser sessions by default.
            </li>
            <li>
              <strong>Credentials in a vault.</strong> Asura keeps passwords and keys out of
              connection settings and logs access to each saved secret.
            </li>
            <li>
              <strong>Lock when you step away.</strong> Set a startup PIN to protect the encryption
              keys and choose how long Asura can sit idle before it locks.
            </li>
          </ul>
          <NuxtLink class="more" to="/workspace#security">
            How Asura protects your data <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>
        <div>
          <Screenshot
            file="settings-secrets.webp"
            alt="Asura Security &amp; Secrets settings with app encryption on and a five-minute idle lock"
          />
          <p class="split-feature__caption">
            Session history is off by default. Turn it on to remember names and locations.
            Commands, terminal output, and credentials stay out of that history.
          </p>
        </div>
      </div>
    </section>

    <DownloadSection heading-tag="h2" />

    <FaqList :faqs="faqs" title="Common questions" />
  </main>
</template>

<style scoped>
.intro { isolation: isolate; }

.hero {
  position: relative;
  padding-block: clamp(42px, 4.5vw, 72px) clamp(32px, 3vw, 52px);
  text-align: center;
}

.hero::before {
  content: '';
  position: absolute;
  z-index: -1;
  inset: 0 0 -160px;
  background: url('../assets/images/signal-light.webp') center / 100% 100% no-repeat;
  mask-image:
    linear-gradient(black 62%, transparent),
    radial-gradient(ellipse 48% 105% at 50% 38%, transparent 47%, black 84%);
  mask-composite: intersect;
  pointer-events: none;
}

html[data-theme="dark"] .hero::before {
  background-image: url('../assets/images/signal-dark.webp');
}

h1 {
  font-size: clamp(34px, 4.9vw, 70px);
  line-height: 1.05;
  font-weight: 540;
  letter-spacing: -.058em;
  text-wrap: balance;
}

.hero p {
  max-width: 66ch;
  margin: 20px auto 0;
  color: var(--muted);
  font-size: clamp(16px, 1.18vw, 18px);
  line-height: 1.6;
  text-wrap: balance;
}

.ctas { margin-top: 26px; }
.secondary { background: color-mix(in srgb, var(--surface) 72%, transparent); }
.secondary:hover { background: var(--surface-2); }

.availability {
  display: flex;
  align-items: center;
  justify-content: center;
  flex-wrap: wrap;
  gap: 10px;
  margin-top: 16px;
  font-size: 12.5px;
  color: var(--faint);
}

.availability i {
  width: 3px;
  height: 3px;
  background: currentColor;
  border-radius: 50%;
}

/* Why switch */
.why-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 1px;
  border: 1px solid var(--line);
  background: var(--line);
  margin-top: 44px;
}

.why-card {
  background: var(--bg);
  padding: 28px 30px;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.why-card__icon {
  width: 22px;
  height: 24px;
  color: var(--accent);
  display: grid;
  place-items: center;
  margin-bottom: 4px;
}

.why-card h3 {
  font-size: 21px;
  letter-spacing: -0.02em;
}

.why-card__text {
  color: var(--muted);
  font-size: 15.5px;
  line-height: 1.6;
}

.engineering-strip {
  margin-top: 26px;
  padding: 16px 22px;
  border-radius: var(--radius);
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
  border-bottom: 1px solid var(--line);
  margin-top: 40px;
}

.uc-card {
  display: grid;
  grid-template-columns: minmax(max-content, 28%) 1fr 22px;
  grid-template-areas: 'title summary arrow';
  align-items: center;
  gap: 8px 5%;
  padding: 28px var(--gutter);
  border-top: 1px solid var(--line);
  text-decoration: none;
  transition: background-color .16s ease;
}

.uc-card:is(:hover, :focus-visible) { background: var(--accent-soft); }
.uc-card svg {
  grid-area: arrow;
  color: var(--faint);
  justify-self: center;
  transition: transform .16s ease;
}

.uc-card:hover svg { transform: translate(2px, -2px); }

.uc-card h3 {
  grid-area: title;
  font-size: 23px;
  letter-spacing: -.025em;
}

.uc-card__summary {
  grid-area: summary;
  color: var(--muted);
  font-size: 15.5px;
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

.security { align-items: center; }

.split-feature--flip {
  align-items: center;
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
  border-radius: var(--radius);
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
  border-radius: 2px;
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

.split-feature__caption {
  margin-top: 12px;
  font-size: 14px;
  color: var(--faint);
}

/* Dark AI section */
html:not([data-theme="dark"]) .authority {
  --bg-alt: #0c171d;
  --text: #f1f9f7;
  --line-soft: #273940;
  --accent: #b6d7e2;
  --muted: #c1d3d3;
  --faint: #9fb6b5;
  --line: #3d5858;
}

.authority {
  background: var(--bg-alt);
  color: var(--text);
}

.authority .section-title em,
.authority .more {
  color: var(--accent);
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
  color: var(--muted);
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
  --window-shadow: 0 28px 60px -24px rgba(0, 0, 0, 0.7);
}

.authority__figure figcaption {
  margin-top: 14px;
  font-size: 14px;
  color: var(--faint);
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
}

.authority__rows h3 svg {
  color: var(--accent);
  flex: none;
}

.authority__rows p {
  color: var(--muted);
  font-size: 15px;
  line-height: 1.6;
}

.authority__rows code {
  background: rgba(255, 255, 255, 0.1);
  border-color: rgba(255, 255, 255, 0.14);
}

.authority__cta {
  padding-top: 22px;
}

@media (max-width: 1200px) {
  .hero::before {
    mask-image:
      linear-gradient(black 62%, transparent),
      radial-gradient(ellipse 56% 110% at 50% 38%, transparent 53%, black 84%);
  }
}

@media (max-width: 960px) {
  .hero::before {
    bottom: -90px;
    background-size: cover;
    background-position: 66% center;
    mask-image:
      linear-gradient(black 60%, transparent),
      radial-gradient(ellipse 60% 115% at 50% 44%, transparent 64%, black 87%);
  }
  .why-grid { grid-template-columns: 1fr; }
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

  .uc-card {
    grid-template-columns: 1fr 22px;
    grid-template-areas: 'title arrow' 'summary summary';
  }
}

@media (max-width: 820px) {
  .why-card { padding: 22px; }
  .availability .chip { display: none; }
  .ctas { gap: 9px; }
  .ctas :deep(.btn) { font-size: 14px; padding-inline: 12px; }
}

@media (max-width: 620px) {
  .hero::before {
    bottom: auto;
    height: 224px;
    background-position: right top;
    mask-image:
      linear-gradient(black 5%, transparent 95%),
      radial-gradient(ellipse 62% 73% at 50% 52%, transparent 59%, black 92%);
  }
  .hero p { margin-top: 16px; }
  .ctas { margin-top: 22px; }
  .availability { font-size: clamp(10px, 3vw, 12px); gap: 7px; }
}

@media (max-width: 500px) {
  h1 { font-size: clamp(32px, 9vw, 42px); }
  h1 br { display: none; }
  .ctas :deep(.dl) { width: 100%; }
  .ctas :deep(.dl__main), .ctas :deep(.dl__choose), .secondary { flex: 1; justify-content: center; }
}
</style>
