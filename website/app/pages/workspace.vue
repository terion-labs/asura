<script setup lang="ts">
import { ArrowRight } from '@lucide/vue'
import { databases, fileProviders, networkRoutes, platforms } from '~/content/facts'

useSitePage('Inside the workspace', 'Save a layout for each environment. Inspect the native terminal, browser, database, Docker, Kubernetes and monitoring panels in Asura.')

const base = useRuntimeConfig().app.baseURL
</script>

<template>
  <main>
    <div class="wrap page-title">
      <p class="eyebrow">Inside the desktop app</p>
      <h1>Open the project.<br /><em>Bring the setup.</em></h1>
      <p class="section-lede">Keep the shell, private dashboard and SQL client for a service together. Save that layout as a screen and reopen it the next time you’re on call.</p>
      <NuxtLink class="btn btn--primary" to="/start">Build your first workspace <ArrowRight :size="17" /></NuxtLink>
    </div>
    <section id="panels" class="section section--alt">
      <div class="wrap">
        <h2 class="section-title">What goes on your screen?</h2>
        <p class="section-lede">Select a panel to see it in Asura. Open the screenshot for a closer look.</p>
        <PanelTour />
      </div>
    </section>
    <section class="wrap section">
      <div class="chapter">
        <h2 class="section-title">What stays when you leave?</h2>
        <div class="rows">
          <div><h3>Your layout</h3><p>Split the window, stack tabs and save the screen. Give one service a debugging layout and a second one for routine checks.</p></div>
          <div><h3>Your browser session</h3><p>Each workspace keeps its own cookies. Stay signed into two accounts on the same site without switching profiles in your everyday browser.</p></div>
          <div><h3>A remote job, with tmux or Screen</h3><p>When session continuity is enabled on a compatible host, a remote build keeps running through a Wi-Fi drop. Reattach when you reconnect. Saving a layout alone won’t keep a process alive.</p></div>
        </div>
      </div>
    </section>
    <section class="section section--alt">
      <div class="wrap">
        <p class="eyebrow">Network boundaries</p>
        <h2 class="section-title">Choose what goes through the tunnel.</h2>
        <div class="boundaries">
          <article v-for="item in [
            { title: 'A single panel', shot: 'workspace-browser-remote', text: 'Select an SSH connection in Browser to reach the server’s localhost. Other panels can still use your machine.' },
            { title: 'A workspace route', shot: 'settings-networking', text: 'Assign a VPN or proxy to one workspace. The kill switch covers routed traffic. Programs that ignore proxy settings can bypass it.' },
            { title: 'An isolated VM', shot: 'settings-workspace-editor-isolated', text: `On ${platforms.isolation}, give a workspace its own Linux filesystem and network. Choose the folders to mount and the route it can use.` },
          ]" :key="item.shot">
            <a class="shot" :href="`${base}shots/${item.shot}.webp`"><img :src="`${base}shots/${item.shot}.webp`" width="1760" height="1100" :alt="item.title" loading="lazy" /></a>
            <h3>{{ item.title }}</h3><p>{{ item.text }}</p>
          </article>
        </div>
        <NuxtLink class="more" to="/workflows/client-networks">Set up two client networks <ArrowRight :size="17" /></NuxtLink>
      </div>
    </section>
    <section class="wrap section chapter">
      <h2 class="section-title">Will it work with my stack?</h2>
      <div class="rows">
        <div><h3>Data</h3><p>{{ databases.join(', ') }}. Redis has a dedicated key browser.</p></div>
        <div><h3>Files</h3><p>Queue transfers across {{ fileProviders.join(', ') }}.</p></div>
        <div><h3>Network routes</h3><p>{{ networkRoutes.join(', ') }}.</p></div>
        <div><h3>Desktop support</h3><p>{{ platforms.shipped }} and {{ platforms.linux }}. Linux has read-only Docker, with Git and VM isolation currently limited to Mac.</p><NuxtLink class="more" to="/start#download">Get the right build <ArrowRight :size="17" /></NuxtLink></div>
      </div>
    </section>
  </main>
</template>

<style scoped>
.tour { margin-top: 34px; }
.boundaries { display: grid; grid-template-columns: repeat(3, 1fr); gap: 32px; margin: 40px 0; }
.shot { display: block; cursor: zoom-in; }
.boundaries h3 { font-size: 22px; margin: 26px 0 10px; }
.boundaries p { color: var(--muted); }
@media(max-width: 760px) { .boundaries { grid-template-columns: 1fr; } }
</style>
