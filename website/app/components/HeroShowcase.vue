<script setup lang="ts">
import { Cable, Database, Globe, Layers, Maximize2, Play, SquareTerminal } from '@lucide/vue'

const base = useRuntimeConfig().app.baseURL

const views = [
  {
    id: 'terminals',
    label: 'Multi-host Terminals',
    shortLabel: 'Terminals',
    icon: SquareTerminal,
    shot: 'workspace-terminals.webp',
    alt: 'Asura desktop window showing four terminals in a split grid: two SSH servers, a local shell, and a Docker container',
    caption: 'Local shells, SSH servers, and Docker containers in one split grid — rendered natively with Ghostty’s engine.',
  },
  {
    id: 'browser',
    label: 'Remote Localhost',
    shortLabel: 'Browser',
    icon: Globe,
    shot: 'workspace-browser-remote.webp',
    alt: 'Embedded Chromium browser panel pointed at production-api over SSH loading localhost:3000',
    caption: 'Point the embedded Chromium panel at an SSH host and open localhost:3000 or internal hostnames directly — no ssh -L.',
  },
  {
    id: 'kubernetes',
    label: 'Kubernetes & AI',
    shortLabel: 'K8s & AI',
    icon: Layers,
    shot: 'workspace-kubernetes-agent.webp',
    alt: 'Kubernetes pods view beside the AI Agent sidebar asking approval before scaling a deployment from 2 to 3 replicas',
    caption: 'Inspect live pods beside the optional AI agent. Every cluster change waits for your explicit click, and secrets stay hidden.',
  },
  {
    id: 'database',
    label: 'SQL & Data',
    shortLabel: 'Databases',
    icon: Database,
    shot: 'workspace-database.webp',
    alt: 'PostgreSQL table browser with inline row inspector and SQL query bar inside Asura',
    caption: 'Query and edit 11 database engines plus Redis in the same window — locally or routed over the same SSH tunnels.',
  },
  {
    id: 'networking',
    label: 'Per-Workspace VPN',
    shortLabel: 'VPNs',
    icon: Cable,
    shot: 'settings-networking.webp',
    alt: 'Asura Networking settings listing WireGuard, Tailscale, Cisco AnyConnect, OpenVPN, and SOCKS5 proxy routes with a kill switch',
    caption: 'Assign WireGuard, Tailscale, Cisco AnyConnect, OpenVPN, or a proxy per workspace without changing your laptop’s system VPN.',
  },
] as const

const activeIndex = ref(-1)
const active = computed(() => views[activeIndex.value]!)
</script>

<template>
  <section id="showcase" class="showcase" aria-label="Asura desktop app preview">
    <div class="showcase__frame">
      <WorkflowFilm v-if="activeIndex === -1" />
      <a
        v-else
        class="showcase__media"
        :href="`${base}shots/${active.shot}`"
        target="_blank"
        rel="noopener"
        :aria-label="`Open full-size screenshot: ${active.label}`"
      >
        <Transition name="fade" mode="out-in">
          <img
            :key="active.id"
            :src="`${base}shots/${active.shot}`"
            :alt="active.alt"
            width="1760"
            height="1100"
            fetchpriority="high"
          />
        </Transition>
      </a>
    </div>

    <div class="showcase__bar">
      <div class="showcase__tabs" role="tablist" aria-label="App views">
        <button
          type="button"
          role="tab"
          :aria-selected="activeIndex === -1"
          :class="['showcase__tab', { 'showcase__tab--on': activeIndex === -1 }]"
          @click="activeIndex = -1"
        >
          <Play :size="14" aria-hidden="true" /> In motion
        </button>
        <button
          v-for="(view, i) in views"
          :key="view.id"
          type="button"
          role="tab"
          :aria-selected="activeIndex === i"
          :class="['showcase__tab', { 'showcase__tab--on': activeIndex === i }]"
          @click="activeIndex = i"
        >
          <component :is="view.icon" :size="15" aria-hidden="true" />
          <span class="showcase__label-full">{{ view.label }}</span>
          <span class="showcase__label-short">{{ view.shortLabel }}</span>
        </button>
      </div>

      <div v-if="activeIndex !== -1" class="showcase__meta" aria-live="polite">
        <p>{{ active.caption }}</p>
        <a
          class="showcase__zoom"
          :href="`${base}shots/${active.shot}`"
          target="_blank"
          rel="noopener"
        >
          <Maximize2 :size="14" aria-hidden="true" /> Full size
        </a>
      </div>
    </div>
  </section>
</template>

<style scoped>
.showcase {
  width: min(92%, 1140px);
  margin: 42px auto 0;
}

.showcase__frame {
  border-radius: 15px;
  overflow: hidden;
  background: #141416;
  border: 1px solid #302d29;
  box-shadow:
    0 26px 64px -18px rgba(34, 21, 6, 0.44),
    0 0 0 5px rgba(255, 252, 245, 0.42),
    0 0 0 6px rgba(57, 40, 24, 0.16);
}

.showcase__media {
  display: block;
  aspect-ratio: 16 / 10;
  cursor: zoom-in;
  background: #141416;
}

.showcase__media img {
  width: 100%;
  height: 100%;
  object-fit: cover;
  display: block;
}

.showcase__bar {
  padding: 20px 0 36px;
  border-bottom: 1px solid var(--line);
}

.showcase__tabs {
  display: flex;
  flex-wrap: wrap;
  justify-content: center;
  gap: 8px;
}

.showcase__tab {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  padding: 8px 14px;
  border-radius: 999px;
  border: 1px solid var(--line);
  background: var(--surface);
  color: var(--muted);
  font-size: 13.5px;
  font-weight: 550;
  transition: color 0.15s ease, border-color 0.15s ease, background 0.15s ease;
}

.showcase__tab:hover {
  color: var(--text);
  border-color: #9e9485;
}

.showcase__tab--on {
  background: var(--text);
  border-color: var(--text);
  color: var(--surface);
}

.showcase__tab--on:hover {
  color: var(--surface);
  border-color: var(--text);
}

.showcase__label-short {
  display: none;
}

.showcase__meta {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 20px;
  margin-top: 18px;
  padding-inline: 4px;
}

.showcase__meta p {
  color: var(--muted);
  font-size: 15px;
  max-width: 72ch;
}

.showcase__zoom {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  flex: none;
  font-size: 13px;
  font-weight: 550;
  color: var(--faint);
  text-decoration: none;
}

.showcase__zoom:hover {
  color: var(--accent);
}

.fade-enter-active {
  transition: opacity 0.22s ease;
}

.fade-leave-active {
  transition: opacity 0.12s ease;
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

@media (max-width: 1100px) {
  .showcase {
    width: 94%;
    margin-top: 32px;
  }

  .showcase__label-full {
    display: none;
  }

  .showcase__label-short {
    display: inline;
  }

  .showcase__tab {
    padding: 7px 12px;
    font-size: 13px;
  }

  .showcase__meta {
    flex-direction: column;
    gap: 8px;
  }
}
</style>
