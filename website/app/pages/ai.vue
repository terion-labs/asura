<script setup lang="ts">
import { ArrowRight, ArrowUpRight, Bot, Hand, Network, SlidersHorizontal, KeyRound, LockKeyhole, Terminal } from '@lucide/vue'
import { providers, providersComingSoon, repoUrl } from '~/content/facts'

useSitePage(
  'AI agent, permissions, and privacy',
  'Learn how Asura’s optional in-process AI agent works inside your terminals, SSH-routed browser, databases, and Kubernetes clusters with explicit approvals, instant keyboard takeover, and credential vaults.',
)

const permissions = [
  {
    level: 'Off',
    badge: 'Disabled',
    text: 'The capability is completely unavailable to the agent. Kubernetes and desktop app automation start Off by default.',
  },
  {
    level: 'Ask',
    badge: 'Default for changes',
    text: 'Every proposed command, file edit, SQL write, or cluster mutation pauses and shows its exact target until you click Approve Once or Deny.',
  },
  {
    level: 'Auto',
    badge: 'Routine & read-only',
    text: 'Allows eligible observations and routine actions without prompting each time. Clicks and keystrokes in other desktop apps still require approval.',
  },
  {
    level: 'Full access',
    badge: 'Time-bounded',
    text: 'Explicitly grants broader autonomy for a fixed window you choose inside the current workspace.',
  },
]

const topics = [
  { id: 'agent', label: 'Agent controls', icon: Bot },
  { id: 'permissions', label: 'Permissions', icon: SlidersHorizontal },
  { id: 'data', label: 'Data sharing', icon: Network },
]
</script>

<template>
  <main>
    <PageHero
      art="ai"
      headline="AI in your tools,"
      emphasis="on your terms."
      lede="Let an optional agent work in your terminals, browsers, databases, and clusters. Choose your own provider or run a local model with Ollama."
    >
      <a class="btn" href="#permissions">Compare permissions <ArrowRight :size="17" aria-hidden="true" /></a>
    </PageHero>

    <TopicGuide label="AI topics" :topics="topics">
      <section id="agent">
        <h2>How does the agent work?</h2>
        <p>
          The agent runs locally inside Asura and works in the sessions you already have open.
          You don’t need to install anything on your servers.
        </p>
        <figure>
          <Screenshot
            file="workspace-kubernetes-agent.webp"
            alt="Asura asking for explicit approval to scale deployment/api from 2 to 3 replicas, with Deny and Approve Once buttons and raw secret redaction enabled"
          />
          <figcaption>
            Ask-mode approval for a Kubernetes mutation: exact cluster, namespace, and diff are
            shown before execution, with secret redaction active at the bottom right.
          </figcaption>
        </figure>
        <div class="rows">
          <div>
            <Terminal aria-hidden="true" />
            <h3>Drives real terminals &amp; SSH browsers</h3>
            <p>
              Sends real keystrokes over your existing SSH session — so it can handle interactive
              prompts, <code>vim</code>, and TUIs — and inspects SSH-tunneled web pages through
              semantic accessibility snapshots instead of guessed coordinates.
            </p>
          </div>
          <div>
            <LockKeyhole aria-hidden="true" />
            <h3>Typed approvals with exact targets</h3>
            <p>
              In Ask mode, every state-changing action displays the exact resource, command, or
              preview diff. Approve once or deny in one click.
            </p>
          </div>
          <div>
            <Hand aria-hidden="true" />
            <h3>Instant keyboard takeover</h3>
            <p>
              Press any key in a terminal the agent is driving and its input lease is revoked
              immediately. You never have to fight the agent for control of a shell.
            </p>
          </div>
          <div>
            <KeyRound aria-hidden="true" />
            <h3>Saved credentials stay in your vault</h3>
            <p>
              The agent uses session handles to work with saved connections. Asura retrieves
              credentials from the vault when it connects and redacts recognized secrets
              pasted into chat by default.
            </p>
          </div>
        </div>
      </section>

      <section id="permissions">
        <h2>What can the agent do on its own?</h2>
        <p>Set a permission level for each capability in each workspace.</p>
        <div class="rows">
          <article v-for="item in permissions" :key="item.level">
            <h3>{{ item.level }} <span>{{ item.badge }}</span></h3>
            <p>{{ item.text }}</p>
          </article>
        </div>
      </section>

      <section id="data">
        <h2>Where does your data go?</h2>
        <p>
          You choose which model or external tool sees workspace context.
          Asura has no hosted AI proxy and sends no usage telemetry.
        </p>
        <div class="rows">
          <div>
            <h3>Stays on your computer</h3>
            <p>
              The agent runs inside the desktop app. Asura stores saved credentials in
              <NuxtLink to="/security#credentials">your credential vault</NuxtLink>.
              Secrets printed in the terminal can still appear in output you share with a model.
            </p>
          </div>
          <div>
            <h3>Sent only to the model you choose</h3>
            <p>
              Messages, selected terminal output, and inspected page content go directly from your
              machine to your configured provider — or stay 100% local with Ollama.
            </p>
            <p class="provider-list">
              <strong>Supported now:</strong> {{ providers.join(' · ') }}.<br />
              <span>Coming soon: {{ providersComingSoon.join(', ') }}.</span>
            </p>
          </div>
          <div>
            <h3>External agents over localhost MCP</h3>
            <p>
              Prefer using Claude Code, Codex, or another MCP client? Turn on Asura’s opt-in
              localhost MCP server (off by default). External tools go through the exact same
              workspace permissions, approval prompts, and action audit.
            </p>
            <a class="more" :href="`${repoUrl}/blob/main/docs/agent-tool-sequences-and-mcp.md`">
              Read the MCP setup guide <ArrowUpRight :size="17" aria-hidden="true" />
            </a>
          </div>
        </div>
      </section>
    </TopicGuide>
  </main>
</template>

<style scoped>
#agent .rows svg {
  float: left;
  width: 20px;
  margin-right: 10px;
  margin-top: 2px;
  color: var(--accent);
}
figure { margin: 28px 0 0; }
figcaption { font-size: 14px; color: var(--faint); margin-top: 12px; }
article h3 { display: flex; align-items: center; gap: 12px; flex-wrap: wrap; }
article span { font: 13px var(--mono); color: var(--faint); }

.provider-list {
  margin-top: 12px;
  font-size: 14px;
  color: var(--muted);
}

.provider-list span {
  color: var(--faint);
}
</style>
