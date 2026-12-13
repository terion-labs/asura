<script setup lang="ts">
import { ArrowRight, ArrowUpRight, Hand, LockKeyhole, Terminal } from '@lucide/vue'
import { providers, repoUrl } from '~/content/facts'

useSitePage('AI and permissions', 'Choose your model, inspect proposed actions and take back the terminal by typing. Learn how Asura handles permissions, credentials and MCP.')
const base = useRuntimeConfig().app.baseURL
</script>

<template>
  <main>
    <div class="wrap page-title">
      <p class="eyebrow">AI &amp; permissions</p>
      <h1>Who runs the next <em>command?</em></h1>
      <p class="section-lede">Work by hand, ask your model to investigate, or let an external agent use Asura through MCP. You decide which capabilities it gets in this workspace.</p>
      <NuxtLink class="btn btn--primary" to="/#demo">Try an approval in the 502 demo <ArrowRight :size="16" /></NuxtLink>
    </div>
    <section class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">A failed deployment</p>
        <h2 class="section-title">Ask for evidence first.</h2>
        <blockquote>“Check the previous pod logs and the database port. Show me the mismatch before you change anything.”</blockquote>
        <div class="review">
          <div class="rows">
            <div><Terminal /><h3>Choose the scope</h3><p>Start with the relevant workspace and enable only the tools you need. Kubernetes and desktop actions start off. A prompt describes your goal. Permissions enforce the limits.</p></div>
            <div><LockKeyhole /><h3>Review the target</h3><p>Use Ask mode for changes. Check the command and the affected service before granting a single approval. Decline if the evidence is incomplete.</p></div>
            <div><Hand /><h3>Take back the keyboard</h3><p>Type in the terminal the agent is driving and it loses control of input. A command that already started can keep running.</p></div>
          </div>
          <figure>
            <a class="shot" :href="`${base}shots/workspace-agent-approval.webp`">
              <img :src="`${base}shots/workspace-agent-approval.webp`" width="1760" height="1100" alt="Asura asking for permission to navigate the browser" />
            </a>
            <figcaption>An approval request for a browser action. Open the capture to inspect it.</figcaption>
          </figure>
        </div>
      </div>
    </section>
    <section class="wrap section chapter">
      <div>
        <p class="eyebrow">Permission levels</p>
        <h2 class="section-title">Decide where to pause.</h2>
      </div>
      <div class="rows">
        <div><h3>Off</h3><p>Keep a capability unavailable. Leave Kubernetes actions off if the investigation only needs an existing log view.</p></div>
        <div><h3>Ask</h3><p>Review a proposed action before it runs. Start here for terminal commands, file writes and database changes.</p></div>
        <div><h3>Auto</h3><p>Allow eligible observations and routine actions without a prompt each time. Desktop clicks and keystrokes still require approval.</p></div>
        <div><h3>Full access</h3><p>Grant broader access for a limited time. Check the workspace and duration first.</p></div>
      </div>
    </section>
    <section class="section section--alt">
      <div class="wrap chapter">
        <h2 class="section-title">Where does the data go?</h2>
        <div class="rows">
          <div><h3>On your computer</h3><p>Asura runs the agent locally. Stored credentials use the macOS Keychain or Linux Secret Service. The agent can work with a connected session through a handle. A secret printed in the terminal can still appear in the context it reads.</p></div>
          <div><h3>To your model</h3><p>Messages, shared output and page content can reach the provider you select. Use a local model with Ollama or connect an existing account. Providers may charge for usage.</p>
            <details><summary>Supported providers</summary><p>{{ providers.join(' · ') }}</p></details>
          </div>
          <div><h3>To an external agent</h3><p>The optional MCP server listens on localhost and is off by default. When enabled, tools use the same workspace policy, approvals and action audit. Check the external agent’s own data settings too.</p>
            <a class="more" :href="`${repoUrl}/blob/main/docs/agent-tool-sequences-and-mcp.md`">Configure MCP <ArrowUpRight :size="17" /></a>
          </div>
        </div>
      </div>
    </section>
  </main>
</template>

<style scoped>
blockquote { margin: 34px 0 50px; border-left: 2px solid var(--orange); padding-left: 24px; font: italic 400 clamp(25px, 3vw, 40px)/1.22 var(--serif); max-width: 43ch; }
.review { display: grid; grid-template-columns: 38% 56%; gap: 6%; align-items: center; }
.review svg { float: left; width: 20px; margin-right: 10px; color: var(--accent); }
figure { margin: 0; }
.shot { display: block; cursor: zoom-in; }
figcaption { font-size: 14px; color: var(--muted); margin-top: 18px; }
summary { cursor: pointer; color: var(--accent); margin-block: 12px; }
@media(max-width: 800px) { .review { grid-template-columns: 1fr; gap: 32px; } }
</style>
