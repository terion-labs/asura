<script setup lang="ts">
import { ArrowRight } from '@lucide/vue'
import { linuxInstallUrl, platforms, repoUrl } from '~/content/facts'

useSitePage(
  'Download and get started',
  'Download Asura for macOS (Apple silicon) or Linux (.deb, .rpm, AppImage, .tar.gz), install in seconds, and test your first SSH-routed workspace.',
)

const linuxTab = ref<'deb' | 'rpm' | 'appimage'>('deb')

const installCommands: Record<'deb' | 'rpm' | 'appimage', { label: string; cmd: string; note: string }> = {
  deb: {
    label: 'Debian / Ubuntu (.deb)',
    cmd: `curl -fLO https://github.com/terion-labs/asura/releases/latest/download/Asura-linux-x64.deb
sudo apt install ./Asura-linux-x64.deb`,
    note: 'Installs /opt/asura, puts asura on PATH, and sets up Chromium’s sandbox helper. Replace linux-x64 with linux-arm64 on ARM.',
  },
  rpm: {
    label: 'Fedora / RHEL (.rpm)',
    cmd: `curl -fLO https://github.com/terion-labs/asura/releases/latest/download/Asura-linux-x64.rpm
sudo dnf install ./Asura-linux-x64.rpm`,
    note: 'Installs /opt/asura, puts asura on PATH, and configures required libraries. Replace linux-x64 with linux-arm64 on ARM.',
  },
  appimage: {
    label: 'AppImage (in-app updates)',
    cmd: `curl -fLO https://github.com/terion-labs/asura/releases/latest/download/Asura-x86_64.AppImage
chmod +x Asura-x86_64.AppImage
./Asura-x86_64.AppImage`,
    note: 'Updates itself in place. Needs FUSE (fuse3) and an unlocked desktop keyring. Use Asura-aarch64.AppImage on ARM.',
  },
}

const troubleshooting = [
  {
    q: 'My SSH terminal connects, but the Browser panel cannot reach localhost on the server.',
    a: 'Check that the Browser panel’s host selector is set to your SSH connection (not Local), that your service is listening on that port, and that the SSH server allows TCP forwarding (AllowTcpForwarding yes).',
  },
  {
    q: 'Which Linux package should I pick?',
    a: 'Use .deb on Debian/Ubuntu and .rpm on Fedora/RHEL — both configure Chromium’s sandbox helper automatically (needed on Ubuntu 24.04+ where unprivileged user namespaces are restricted). Use the AppImage if you want in-app updates, or the .tar.gz archive for other distros.',
  },
  {
    q: 'What are the current platform differences between macOS and Linux?',
    a: `Asura for ${platforms.shipped} includes the Git panel, signed builds, and in-app updates. Early builds for ${platforms.linux} are unsigned and include a read-only Docker panel. ${platforms.upcoming}.`,
  },
  {
    q: 'Can I use Asura purely locally without any remote servers or AI?',
    a: 'Yes. Open local Ghostty terminals, point the Browser at your local dev server, browse local SQLite/Postgres/Docker instances, and save multi-panel layouts — with AI completely unconfigured.',
  },
]
</script>

<template>
  <main>
    <PageHero
      art="start"
      headline="Get Asura for"
      emphasis="macOS and Linux."
      lede="Free and open source under AGPL-3.0-only. The early alpha runs on Apple silicon and Linux. Windows is on the way."
    >
      <DownloadButton />
      <a class="btn" href="#install">Installation guide <ArrowRight :size="17" aria-hidden="true" /></a>
    </PageHero>

    <DownloadSection standalone />

    <section id="install" class="wrap section chapter">
      <div>
        <h2 class="section-title">Up and running in a minute.</h2>
        <p class="section-lede">
          On macOS, unzip and drag Asura to Applications (signed and notarized, with in-app
          updates). On Linux, copy the package command below.
        </p>
        <a class="more" :href="linuxInstallUrl">
          Full Linux &amp; sandbox notes <ArrowRight :size="17" aria-hidden="true" />
        </a>
      </div>

      <div class="install-box">
        <div class="install-tabs" role="tablist" aria-label="Linux package format">
          <button
            v-for="(item, key) in installCommands"
            :key="key"
            type="button"
            role="tab"
            :aria-selected="linuxTab === key"
            :class="{ on: linuxTab === key }"
            @click="linuxTab = key"
          >
            {{ item.label }}
          </button>
        </div>
        <pre class="code-block"><code>{{ installCommands[linuxTab].cmd }}</code></pre>
        <p class="install-note">{{ installCommands[linuxTab].note }}</p>
      </div>
    </section>

    <section id="first-session" class="section section--alt">
      <div class="wrap chapter">
        <div>
          <h2 class="section-title">Try remote localhost over SSH.</h2>
          <p class="section-lede">
            The fastest way to see why Asura feels different — no AI API key required.
          </p>
        </div>
        <div class="rows">
          <div>
            <h3>01 &nbsp; Connect an SSH terminal</h3>
            <p>
              Create a new SSH connection using your existing key, SSH agent, or password, and open
              a terminal panel on that host.
            </p>
          </div>
          <div>
            <h3>02 &nbsp; Point a Browser panel at the same host</h3>
            <p>
              Split a Browser panel beside the terminal, switch its host selector from
              <code>Local</code> to your SSH connection, and open a service listening on the remote
              box (for example <code>http://localhost:3000</code>).
            </p>
          </div>
          <div>
            <h3>03 &nbsp; Save the layout as a screen</h3>
            <p>
              Add a Database, Docker, or Processes panel pointed at the same host, then save the
              screen so the whole environment reopens in one click next time.
            </p>
            <NuxtLink class="more" to="/workspace">
              Explore all panels &amp; workspace features <ArrowRight :size="17" aria-hidden="true" />
            </NuxtLink>
          </div>
        </div>
      </div>
    </section>

    <FaqList :faqs="troubleshooting" title="Installation &amp; platform FAQ" />

    <div class="wrap onward">
      <a :href="`${repoUrl}#build-from-source`">Build from source on GitHub</a>
      <NuxtLink to="/ai">Read how AI &amp; permissions work →</NuxtLink>
    </div>
  </main>
</template>

<style scoped>
.install-box {
  min-width: 0;
  background: var(--surface);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  padding: 20px 22px;
}

.install-tabs {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-bottom: 14px;
}

.install-tabs button {
  border: 1px solid var(--line-soft);
  background: var(--bg-alt);
  color: var(--muted);
  font-size: 13px;
  font-weight: 550;
  padding: 6px 12px;
  border-radius: 3px;
}

.install-tabs button.on {
  background: var(--text);
  border-color: var(--text);
  color: var(--surface);
}

.code-block {
  margin: 0;
  padding: 16px 18px;
  border-radius: var(--radius);
  background: var(--bg-alt);
  color: var(--text);
  font-size: 13px;
  line-height: 1.6;
  overflow-x: auto;
}

html[data-theme="dark"] .code-block {
  background: var(--bg);
  color: var(--text);
}

.code-block code {
  background: transparent;
  border: 0;
  padding: 0;
  color: inherit;
  font-size: inherit;
}

.install-note {
  margin-top: 12px;
  font-size: 13.5px;
  color: var(--faint);
}

.onward {
  display: flex;
  justify-content: space-between;
  gap: 18px;
  flex-wrap: wrap;
  padding-bottom: 64px;
  font-size: 14.5px;
}

.onward a {
  color: var(--muted);
  text-decoration: none;
  font-weight: 550;
}

.onward a:hover {
  color: var(--accent);
}

code { overflow-wrap: anywhere; }
</style>
