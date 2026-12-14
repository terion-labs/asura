<script setup lang="ts">
import {
  ArrowRight, ArrowUpRight, Bot, Cable, Database, KeyRound, Laptop,
  Network, PanelsTopLeft, SquareTerminal, Ticket, Vault,
} from '@lucide/vue'
import { repoUrl } from '~/content/facts'

useSitePage(
  'Workspace security and privacy',
  'Learn how Asura encrypts local data, handles SSH credentials, separates client networks, and controls what AI agents can access and send to a model.',
)

const source = `${repoUrl}/blob/main`
const topics = [
  { id: 'device', label: 'Local data', icon: Laptop },
  { id: 'credentials', label: 'Credentials', icon: KeyRound },
  { id: 'isolation', label: 'Client isolation', icon: PanelsTopLeft },
  { id: 'vpn', label: 'VPN kill switch', icon: Cable },
  { id: 'agent', label: 'AI access', icon: Bot },
  { id: 'data', label: 'Outgoing data', icon: Network },
]

const current = ref('device')
onMounted(() => {
  const sections = topics.map(({ id }) => document.getElementById(id)!)
  function trackSection() {
    const active = sections.findLast(section => section.getBoundingClientRect().top <= window.innerHeight * .3)
    current.value = active?.id ?? 'device'
  }
  trackSection()
  window.addEventListener('scroll', trackSection, { passive: true })
  window.addEventListener('resize', trackSection)
  onBeforeUnmount(() => {
    window.removeEventListener('scroll', trackSection)
    window.removeEventListener('resize', trackSection)
  })
})
</script>

<template>
  <main>
    <div class="wrap page-title">
      <h1>How Asura protects<br /><em>your workspace.</em></h1>
      <p class="section-lede">
        Store credentials in your local vault, separate client networks, and choose
        what an AI agent can see and do.
      </p>
      <a class="btn" :href="`${source}/src/Asura.Infrastructure/ApplicationEncryptionRuntime.cs`">
        Inspect the encryption code <ArrowUpRight :size="17" aria-hidden="true" />
      </a>
    </div>

    <div class="wrap guide">
      <nav aria-label="Security topics">
        <a
          v-for="topic in topics"
          :key="topic.id"
          :href="`#${topic.id}`"
          :aria-current="current === topic.id ? 'location' : undefined"
        >
          <component :is="topic.icon" :size="17" aria-hidden="true" />
          {{ topic.label }}
        </a>
      </nav>

      <div class="topics">
        <section id="device">
          <h2>What if I lose my laptop?</h2>
          <p>
            New Asura profiles encrypt your connection settings and cached file previews
            by default, with a separate random key for each. When you quit, Asura encrypts
            saved browser sessions, including cookies, site storage, and browsing history.
          </p>
          <p>
            If you step away with Asura still open, an idle lock can keep someone else
            out of your sessions. Set a startup PIN and choose a timeout in
            <strong>Settings → Security &amp; Secrets</strong>.
          </p>
          <figure>
            <Screenshot
              file="settings-secrets.webp"
              alt="Security and Secrets settings with encryption enabled, a five-minute idle lock, and session history retention options"
            />
            <figcaption>
              Session history is off by default. This example keeps up to 100 entries for 30 days.
              The history records names and locations and excludes commands, output, and credentials.
            </figcaption>
          </figure>
          <details>
            <summary>How does the PIN protect my keys?</summary>
            <p>
              With the system vault, Asura combines your PIN with a secret from the vault and
              runs 600,000 rounds of PBKDF2 to derive the key that wraps your encryption keys.
              Repeated wrong guesses trigger longer delays that survive a restart.
            </p>
            <p>
              When the keys are sealed at startup, you need the PIN to open them. On supported
              Macs, Touch ID can unlock the app after an idle lock.
            </p>
            <a class="more" :href="`${source}/src/Asura.Infrastructure/StartupProtectionRuntime.cs`">
              Inspect startup protection <ArrowUpRight :size="16" aria-hidden="true" />
            </a>
          </details>
          <details>
            <summary>Can terminal programs change my clipboard?</summary>
            <p>
              Terminal profiles have separate controls for reading and writing the clipboard.
              Set clipboard writes to Ask to review a program’s request before it replaces
              your clipboard contents.
            </p>
            <p>
              When you paste, Asura replaces control characters such as Escape with spaces.
              Line breaks still work, so review multiline commands before pasting.
            </p>
          </details>
        </section>

        <section id="credentials">
          <h2>Where are my credentials stored?</h2>
          <p>
            Asura saves SSH passphrases, database passwords, VPN credentials, and API keys
            in macOS Keychain or Linux Secret Service. If the system store is unavailable,
            a new profile can use an encrypted local vault protected by a passphrase.
          </p>
          <h3>How a saved password reaches OpenSSH</h3>
          <ol class="flow">
            <li>
              <Database aria-hidden="true" />
              <strong>Connection</strong>
              The profile holds a reference to the saved password.
            </li>
            <li>
              <Ticket aria-hidden="true" />
              <strong>One-use ticket</strong>
              A ticket for this connection expires after 30 seconds.
            </li>
            <li>
              <Vault aria-hidden="true" />
              <strong>Vault</strong>
              Asura verifies the ticket before retrieving the password.
            </li>
            <li>
              <SquareTerminal aria-hidden="true" />
              <strong>OpenSSH</strong>
              A helper answers the prompt without putting the password on the command line.
            </li>
          </ol>
          <p>
            Asura records vault access in a local audit log. The log uses a pseudonym for
            the credential and omits its value.
          </p>
          <p>
            <strong>SSH host keys.</strong> Asura asks you to review a new host key and pins
            the key you trust. If the key changes, verify the fingerprint with the server
            owner before accepting it.
          </p>
          <a class="more" :href="`${source}/docs/adr/0014-lifetime-bound-connection-credential-broker.md`">
            Read the credential broker design <ArrowUpRight :size="16" aria-hidden="true" />
          </a>
        </section>

        <section id="isolation">
          <h2>How do I keep two clients separate?</h2>
          <p>
            Give each client a workspace with its own browser profile and network route.
            You can stay signed in to two dashboards at the same address with different
            cookies, even when both clients use the same private IP range. For a one-off
            login, a private browser profile is discarded when its panel closes.
          </p>
          <p>
            For projects that need a separate filesystem and kernel, run the workspace
            in a persistent Linux VM. Choose which host folders to mount. A mounted
            folder is shared with the guest, so only mount what the project needs.
          </p>
          <figure>
            <Screenshot
              file="settings-workspace-editor-isolated.webp"
              alt="Workspace editor with Linux isolation enabled, an OCI image selector, and host folder mounts"
            />
          </figure>
          <NuxtLink class="more" to="/for/client-work">
            Explore client workspace setups <ArrowRight :size="16" aria-hidden="true" />
          </NuxtLink>
        </section>

        <section id="vpn">
          <h2>What happens if my VPN drops?</h2>
          <p>
            With the kill switch enabled, Asura blocks traffic that uses the workspace
            route until it reconnects. Other workspaces can keep using their own routes.
          </p>
          <dl>
            <div>
              <dt>Regular workspace</dt>
              <dd>
                The switch covers routed traffic. A program that ignores proxy settings
                can still connect through your computer’s network.
              </dd>
            </div>
            <div>
              <dt>Isolated workspace</dt>
              <dd>
                The VM enforces the switch at the network boundary. Use this when every
                process in the guest must stop sending traffic if the tunnel fails.
              </dd>
            </div>
          </dl>
          <a class="more" :href="`${source}/docs/adr/0053-persistent-workspace-execution-isolation.md`">
            Read the isolation design <ArrowUpRight :size="16" aria-hidden="true" />
          </a>
        </section>

        <section id="agent">
          <h2>What can an AI agent see and do?</h2>
          <p>
            AI is optional. If you enable it, set permissions for each capability in the
            workspace. In Ask mode, review the proposed action and its target before you
            approve it once or deny it. Typing in a terminal takes back control from the agent.
          </p>
          <figure>
            <Screenshot
              file="workspace-agent-approval.webp"
              alt="AI Agent asking permission to open fleet.example.dev in the browser, with Deny and Approve Once buttons"
            />
            <figcaption>Approving this request allows one navigation to the displayed address.</figcaption>
          </figure>
          <p>
            Asura gives the agent a handle to a session without handing over the saved
            password. It redacts recognized secrets pasted into chat by default. Review
            shared terminal output separately, since commands can print sensitive values.
          </p>
          <div class="links">
            <NuxtLink class="more" to="/ai#permissions">
              Compare permission modes <ArrowRight :size="16" aria-hidden="true" />
            </NuxtLink>
            <a class="more" :href="`${source}/docs/security/agent-tool-threat-model.md`">
              Read the agent threat model <ArrowUpRight :size="16" aria-hidden="true" />
            </a>
          </div>
        </section>

        <section id="data">
          <h2>What leaves my machine?</h2>
          <p>Asura requires no cloud account and sends no usage telemetry.</p>
          <dl>
            <div>
              <dt>Servers and services</dt>
              <dd>
                Commands, queries, and file transfers go to the hosts you select, using
                the connection and network route configured for each panel.
              </dd>
            </div>
            <div>
              <dt>AI providers</dt>
              <dd>
                Messages and shared context, including terminal output and inspected
                pages, go to your configured model provider. Choose a locally hosted
                model to keep inference on your machine.
              </dd>
            </div>
            <div>
              <dt>External tools</dt>
              <dd>
                Asura’s local MCP server is off by default. If you enable it, connected
                clients can request tools under your workspace permissions and receive
                their results. Each client controls what it sends onward.
              </dd>
            </div>
            <div>
              <dt>Update checks</dt>
              <dd>
                Builds with in-app updates contact GitHub to check for new releases.
                <a :href="`${source}/src/Asura.Updates/VelopackApplicationUpdateService.cs`">Inspect the update code</a>.
              </dd>
            </div>
          </dl>
        </section>
      </div>
    </div>
    <div class="wrap finish">
      <h2 class="section-title">Try Asura</h2>
      <NuxtLink class="btn btn--primary" to="/start#download">
        Download for macOS or Linux <ArrowRight :size="17" aria-hidden="true" />
      </NuxtLink>
    </div>
  </main>
</template>

<style scoped>
.page-title {
  position: relative;
  isolation: isolate;
  border-bottom: 1px solid var(--line-soft);
}
.page-title::before {
  content: '';
  position: absolute;
  z-index: -1;
  inset: 0;
  background: url('../assets/images/signal-light.webp') right center / cover no-repeat;
  mask-image: linear-gradient(105deg, transparent 45%, black 92%);
}
html[data-theme="dark"] .page-title::before {
  background-image: url('../assets/images/signal-dark.webp');
}
.page-title h1 { font-size: clamp(38px, 5.4vw, 76px); }
.page-title .section-lede { max-width: 48ch; text-wrap: pretty; }
.guide {
  display: grid;
  grid-template-columns: 23% minmax(0, 1fr);
  gap: 7%;
  align-items: start;
  padding-block: clamp(48px, 6vw, 88px);
}
nav { position: sticky; top: 40px; }
nav a {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 11px 16px;
  border-left: 2px solid var(--line-soft);
  text-decoration: none;
  color: var(--muted);
  font-size: 15px;
  font-weight: 550;
}
nav svg { flex: none; }
nav a:hover { background: var(--bg-alt); }
nav a[aria-current] { border-color: var(--orange); color: var(--text); background: var(--bg-alt); }
section { scroll-margin-top: 40px; }
section + section {
  margin-top: 72px;
  padding-top: 72px;
  border-top: 1px solid var(--line-soft);
}
section h2 {
  font-size: clamp(30px, 3vw, 42px);
  letter-spacing: -.045em;
  text-wrap: balance;
  line-height: 1.08;
}
section p, dl { font-size: 16.5px; color: var(--muted); }
section p { margin-top: 18px; max-width: 75ch; text-wrap: pretty; }
section h3 { margin-top: 32px; font-size: 21px; }
strong, dt { color: var(--text); font-weight: 650; }
figure { margin: 28px 0 0; }
figcaption { font-size: 14px; color: var(--faint); margin-top: 12px; }
.links { display: flex; flex-wrap: wrap; gap: 0 28px; }
.more { margin-top: 22px; font-size: 15px; }
details { margin-top: 26px; border-block: 1px solid var(--line-soft); }
details + details { margin-top: 0; border-top: 0; }
summary {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 14px;
  cursor: pointer;
  padding-block: 18px;
  font-weight: 600;
  list-style: none;
}
summary::-webkit-details-marker { display: none; }
summary::after { content: '+'; font: 20px var(--mono); }
details[open] summary::after { content: '−'; }
details[open] { padding-bottom: 22px; }
summary + p { margin-top: 0; }
.flow {
  list-style: none;
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 22px;
  background: var(--bg-alt);
  padding: 26px;
  margin: 20px 0 24px;
  border: 1px solid var(--line-soft);
  border-radius: var(--radius);
}
.flow li { position: relative; font-size: 14px; color: var(--muted); line-height: 1.5; }
.flow strong { display: block; margin: 12px 0 4px; font-size: 16px; }
.flow svg { display: block; color: var(--accent); stroke-width: 1.65; }
.flow li:not(:last-child)::before,
.flow li:not(:last-child)::after { content: ''; position: absolute; }
.flow li:not(:last-child)::before {
  top: 12px;
  left: 38px;
  right: -8px;
  border-top: 1px solid var(--faint);
}
.flow li:not(:last-child)::after {
  top: 9px;
  right: -8px;
  width: 7px;
  height: 7px;
  border: solid var(--faint);
  border-width: 1px 1px 0 0;
  transform: rotate(45deg);
}
dl { margin: 26px 0 0; border-bottom: 1px solid var(--line-soft); }
dl div { display: grid; grid-template-columns: 28% 1fr; gap: 16px; padding: 20px 0; border-top: 1px solid var(--line-soft); }
dd { margin: 0; }
.finish {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 26px;
  padding-block: 56px;
  border-top: 1px solid var(--line-soft);
}
@media (max-width: 980px) {
  .guide { grid-template-columns: minmax(0,1fr); gap: 44px; }
  nav { position: static; display: grid; grid-template-columns: repeat(3,1fr); gap: 6px; }
  nav a, nav a[aria-current] { border: 0; background: none; padding: 6px 0; color: var(--text); }
  nav a:hover { text-decoration: underline; }
  .page-title .section-lede { max-width: 39ch; }
}
@media (max-width: 720px) {
  .page-title h1 { font-size: clamp(31px, 9.65vw, 39px); }
  .page-title::before { mask-image: linear-gradient(120deg, transparent 56%, #0007); }
  nav { grid-template-columns: repeat(2, 1fr); }
  nav a { font-size: 14px; gap: 8px; }
  section + section { margin-top: 44px; padding-top: 44px; }
  section p, dl { font-size: 16px; }
  dl div { grid-template-columns: 1fr; gap: 5px; }
  .flow { grid-template-columns: 1fr; padding: 22px; gap: 30px; }
  .flow li { padding-left: 40px; }
  .flow svg { position: absolute; left: 0; top: 0; }
  .flow strong { margin-top: 0; }
  .flow li:not(:last-child)::before {
    inset: 34px auto -18px 12px;
    border-top: 0;
    border-left: 1px solid var(--faint);
  }
  .flow li:not(:last-child)::after { inset: auto auto -18px 9px; transform: rotate(135deg); }
}
</style>
