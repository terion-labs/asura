<script setup lang="ts">
import { ArrowRight } from '@lucide/vue'
import { linuxInstallUrl } from '~/content/facts'

useSitePage('Download and get started', 'Choose a Mac or Linux build, connect a test server and open a private web page over SSH. Your first workspace needs no AI provider.')
const troubleshooting = [
  { q: 'My shell connects, but the browser cannot reach the page.', a: 'Confirm that the browser host shows your SSH connection. Check the port from a terminal on that host. The SSH server also needs to permit TCP forwarding.' },
  { q: 'Which Linux package should I choose?', a: 'Choose .deb for Debian or Ubuntu and .rpm for Fedora or RHEL. The AppImage supports in-app updates and needs FUSE. The portable archive is an option for other distributions. Check the install guide for browser sandbox requirements.' },
  { q: 'Does the Linux build have the same features as macOS?', a: 'Linux currently has read-only Docker. The Git panel and isolated workspaces are available on Mac. Isolation requires Apple silicon and macOS 26. Linux needs X11 or XWayland and a session D-Bus.' },
  { q: 'Can I use Asura without a server?', a: 'Yes. Start a local shell, add a browser panel with Local selected and open the address printed by your development server. You can also open local files and SQLite databases.' },
  { q: 'Do I need a model subscription?', a: 'No. You can use the desktop tools without configuring AI. When you want an agent, choose a local model or a supported provider. Your provider’s usage terms apply.' },
]
</script>

<template>
  <main>
    <DownloadSection />
    <section id="first-session" class="wrap section chapter">
      <div>
        <p class="eyebrow">First session</p>
        <h2 class="section-title">See a private page beside its logs.</h2>
        <p class="section-lede">Use a test server and a page you recognize. You can leave AI unconfigured for this exercise.</p>
      </div>
      <div class="rows">
        <div><h3>01 &nbsp; Connect a terminal</h3><p>Choose New Connection, select SSH and enter the test host and username. Use an existing key, SSH agent or password. Verify the host key with your administrator before trusting it.</p></div>
        <div><h3>02 &nbsp; Open the private page</h3><p>Add a Browser panel. Choose the same host in place of Local. Enter the address of the web service on that host, for example <code>http://localhost:3000</code>.</p></div>
        <div><h3>03 &nbsp; Confirm the connection</h3><p>Open the service’s access log in the terminal and refresh the browser. Look for a request with the same time and path. Save the screen so you can reopen this layout.</p>
          <NuxtLink class="more" to="/workflows/remote-localhost">Follow the illustrated guide <ArrowRight :size="17" /></NuxtLink>
        </div>
      </div>
    </section>
    <FaqList :faqs="troubleshooting" title="Installation and first connection" />
    <div class="wrap onward"><a :href="linuxInstallUrl">Linux installation instructions</a><NuxtLink to="/#workflows">Explore more workflows →</NuxtLink></div>
  </main>
</template>

<style scoped>
.onward { display: flex; justify-content: space-between; gap: 18px; flex-wrap: wrap; padding-bottom: 64px; }
code { overflow-wrap: anywhere; }
</style>
