<script setup lang="ts">
import { ArrowRight, ArrowUpRight, Hand, KeyRound, LockKeyhole, Terminal } from '@lucide/vue'
import { providers, providersComingSoon, repoUrl } from '~/content/facts'

useSitePage(
  'AI agent, permissions, and privacy',
  'Learn how Asura’s optional in-process AI agent works inside your terminals, SSH-routed browser, databases, and Kubernetes clusters with explicit approvals, instant keyboard takeover, and Keychain secret protection.',
)

const base = useRuntimeConfig().app.baseURL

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
</script>

<template>
  <main>
    <div class="wrap page-title">
      <p class="eyebrow">AI &amp; safety</p>
      <h1>An agent that works in your tools —<br /><em>only when you allow it.</em></h1>
      <p class="section-lede">
        Asura’s AI agent is completely optional. Turn it on when you want help across your
        terminals, private web apps, databases, and clusters — using your own API keys or local
        Ollama models, with hard approval boundaries.
      </p>
      <NuxtLink class="btn btn--primary" to="/start#download">
        Download Asura <ArrowRight :size="16" aria-hidden="true" />
      </NuxtLink>
    </div>

    <section class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">How it operates</p>
        <h2 class="section-title">Real panels. Real approvals. Zero server footprint.</h2>
        <p class="section-lede">
          Instead of running blind background scripts or requiring a remote daemon, the agent runs
          locally inside Asura and uses the exact sessions you already opened.
        </p>

        <div class="review">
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
              <h3>Secrets stay in your OS vault</h3>
              <p>
                Stored passwords, SSH keys, and tokens stay in macOS Keychain or Linux Secret
                Service. The agent receives opaque session handles, and secrets pasted into chat are
                redacted before leaving your machine.
              </p>
            </div>
          </div>

          <figure>
            <a
              class="shot"
              :href="`${base}shots/workspace-kubernetes-agent.webp`"
              target="_blank"
              rel="noopener"
            >
              <img
                :src="`${base}shots/workspace-kubernetes-agent.webp`"
                width="1760"
                height="1100"
                alt="Asura asking for explicit approval to scale deployment/api from 2 to 3 replicas, with Deny and Approve Once buttons and raw secret redaction enabled"
              />
            </a>
            <figcaption>
              Ask-mode approval for a Kubernetes mutation: exact cluster, namespace, and diff are
              shown before execution, with secret redaction active at the bottom right.
            </figcaption>
          </figure>
        </div>
      </div>
    </section>

    <section class="wrap section">
      <p class="eyebrow">Permission levels</p>
      <h2 class="section-title">Set boundaries per capability.</h2>
      <p class="section-lede">
        Every workspace enforces its own capability policy — prompts describe your goal, permissions
        enforce what the agent is actually allowed to execute.
      </p>

      <div class="perm-grid">
        <article v-for="item in permissions" :key="item.level" class="perm-card">
          <div class="perm-card__head">
            <h3>{{ item.level }}</h3>
            <span>{{ item.badge }}</span>
          </div>
          <p>{{ item.text }}</p>
        </article>
      </div>
    </section>

    <section class="section section--alt">
      <div class="wrap chapter">
        <div>
          <p class="eyebrow">Privacy &amp; models</p>
          <h2 class="section-title">Where does your data go?</h2>
          <p class="section-lede">
            Asura has no hosted AI proxy and no telemetry. You decide which model or external
            harness sees workspace context.
          </p>
        </div>
        <div class="rows">
          <div>
            <h3>Stays on your computer</h3>
            <p>
              The agent loop runs in-process inside the native desktop app. Credentials stay in macOS
              Keychain or Linux Secret Service. Note that any secret printed directly to terminal
              output can still appear in terminal text you share with a model.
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
      </div>
    </section>
  </main>
</template>

<style scoped>
.review {
  display: grid;
  grid-template-columns: minmax(0, 42%) minmax(0, 1fr);
  gap: 5%;
  align-items: start;
  margin-top: 44px;
}

.review svg {
  float: left;
  width: 20px;
  margin-right: 10px;
  margin-top: 2px;
  color: var(--accent);
}

.review h3 {
  font-size: 19px;
  margin-bottom: 8px;
}

.review p {
  color: var(--muted);
  font-size: 15px;
}

figure { margin: 0; }
.shot { display: block; cursor: zoom-in; }
figcaption { font-size: 14px; color: var(--faint); margin-top: 14px; }

.perm-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 20px;
  margin-top: 40px;
}

.perm-card {
  background: var(--surface);
  border: 1px solid var(--line-soft);
  border-radius: var(--radius);
  padding: 24px 26px;
}

.perm-card__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 10px;
}

.perm-card__head h3 {
  font-size: 20px;
}

.perm-card__head span {
  font-family: var(--mono);
  font-size: 11.5px;
  color: var(--accent);
  background: var(--accent-soft);
  padding: 3px 9px;
  border-radius: 999px;
}

.perm-card p {
  color: var(--muted);
  font-size: 15px;
}

.provider-list {
  margin-top: 12px;
  font-size: 14px;
  color: var(--muted);
}

.provider-list span {
  color: var(--faint);
}

@media (max-width: 860px) {
  .review,
  .perm-grid {
    grid-template-columns: 1fr;
    gap: 28px;
  }
}
</style>
