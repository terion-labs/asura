<script setup lang="ts">
import {
  ArrowRight,
  Bot,
  Globe,
  HardDrive,
  Layers,
  Network,
  RefreshCw,
  Route,
  ShieldCheck,
  SquareTerminal,
  Terminal,
} from '@lucide/vue'

const { m, fmt, localePath, localizedFacts } = useI18n()

useSitePage(
  () => m.value.home.metaTitle,
  () => m.value.home.metaDescription,
)

const advantageIcons = [Terminal, Globe, RefreshCw, Network] as const
const advantages = computed(() =>
  m.value.home.advantages.map((item, i) => ({
    icon: advantageIcons[i]!,
    title: item.title,
    text: item.text,
  })),
)

const isolationTab = ref<'network' | 'vm'>('network')
const isolationShots = computed(() => ({
  network: {
    shot: 'settings-workspace-editor-networking.webp',
    alt: m.value.home.isolationShots.network.alt,
    caption: m.value.home.isolationShots.network.caption,
  },
  vm: {
    shot: 'settings-workspace-editor-isolated.webp',
    alt: m.value.home.isolationShots.vm.alt,
    caption: m.value.home.isolationShots.vm.caption,
  },
}))

const agentTab = ref<'approvals' | 'cli'>('approvals')
const agentShots = computed(() => ({
  approvals: {
    shot: 'workspace-kubernetes-agent.webp',
    alt: m.value.home.agentShots.approvals.alt,
    caption: m.value.home.agentShots.approvals.caption,
  },
  cli: {
    shot: 'workspace-cli-list.webp',
    alt: m.value.home.agentShots.cli.alt,
    caption: m.value.home.agentShots.cli.caption,
  },
}))

const agentRowIcons = [Terminal, ShieldCheck, Route, Bot] as const
const agentRows = computed(() =>
  m.value.home.agentRows.map((row, i) => ({
    icon: agentRowIcons[i]!,
    title: row.title,
    body: row.body,
  })),
)

const faqs = computed(() => {
  const { shipped, linux, upcoming } = localizedFacts.value.platforms
  return m.value.home.faqs.map(item => ({
    q: item.q,
    a: fmt(item.a, { shipped, linux, upcoming }),
  }))
})
</script>

<template>
  <main>
    <div class="intro">
      <section class="wrap hero">
        <div class="hero-copy">
          <h1>{{ m.home.heroHeadline1 }}<br /> {{ m.home.heroHeadline2 }}</h1>
          <p>{{ m.home.heroLede }}</p>
          <div class="ctas">
            <DownloadButton />
            <a class="btn secondary" href="#panels">
              <Layers :size="15" aria-hidden="true" /> {{ m.home.seeAllPanels }}
            </a>
          </div>
          <div class="availability">
            <span>{{ m.home.availOpenSource }}</span>
            <i aria-hidden="true" />
            <span>{{ m.home.availBeta }}</span>
            <i aria-hidden="true" />
            <span>{{ m.home.availMacos }}<span class="chip">{{ m.home.availAppleSilicon }}</span>{{ m.home.availAndLinux }}</span>
            <i class="chip" aria-hidden="true" />
            <span class="chip">{{ m.home.availNoElectron }}</span>
          </div>
        </div>
      </section>
      <HeroShowcase />
    </div>

    <!-- Why switch -->
    <section id="why" class="section section--flush">
      <div class="wrap">
        <h2 class="section-title">{{ m.home.whyTitle }}</h2>
        <p class="section-lede">{{ m.home.whyLede }}</p>

        <div class="why-grid">
          <article v-for="(item, index) in advantages" :key="index" class="why-card">
            <div class="why-card__icon">
              <component :is="item.icon" :size="20" aria-hidden="true" />
            </div>
            <h3>{{ item.title }}</h3>
            <p class="why-card__text">{{ item.text }}</p>
          </article>
        </div>

        <p class="engineering-strip">
          <RichText :text="m.home.engineeringStrip" :links="{ security: localePath('/#security') }" />
        </p>
      </div>
    </section>

    <!-- All 10 panels -->
    <section id="panels" class="section section--alt">
      <div class="wrap">
        <div class="panels-head">
          <div>
            <h2 class="section-title">{{ m.home.panelsTitle }}</h2>
            <p class="section-lede">{{ m.home.panelsLede }}</p>
          </div>
          <NuxtLink class="more" :to="localePath('/workspace')">
            {{ m.home.panelsMore }} <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>

        <PanelTour initial="database" />
      </div>
    </section>

    <!-- Session continuity & daily flow -->
    <section id="continuity" class="section">
      <div class="wrap split-feature split-feature--flip">
        <div class="split-feature__copy">
          <h2 class="section-title">{{ m.home.continuityTitle }}<br /><em>{{ m.home.continuityEmphasis }}</em></h2>
          <p class="section-lede">
            <RichText :text="m.home.continuityLede" />
          </p>

          <ul class="feature-points">
            <li v-for="(point, index) in m.home.continuityPoints" :key="index">
              <strong>{{ point.lead }}</strong> <RichText :text="point.body" />
            </li>
          </ul>

          <NuxtLink class="more" :to="localePath('/for/remote-servers')">
            {{ m.home.continuityMore }} <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>

        <div class="split-feature__visual">
          <SessionContinuity />
        </div>
      </div>
    </section>

    <!-- Per-workspace networking & VM isolation -->
    <section id="networking" class="section section--alt">
      <div class="wrap split-feature">
        <div class="split-feature__copy">
          <h2 class="section-title">{{ m.home.networkingTitle }}<br /><em>{{ m.home.networkingEmphasis }}</em></h2>
          <p class="section-lede">{{ m.home.networkingLede }}</p>

          <ul class="feature-points">
            <li v-for="(point, index) in m.home.networkingPoints" :key="index">
              <strong>{{ point.lead }}</strong> {{ point.body }}
            </li>
          </ul>

          <NuxtLink class="more" :to="localePath('/for/client-work')">
            {{ m.home.networkingMore }} <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>

        <div class="split-feature__visual">
          <div class="seg" role="tablist" :aria-label="m.home.isolationTabsAria">
            <button
              type="button"
              role="tab"
              :aria-selected="isolationTab === 'network'"
              :class="{ on: isolationTab === 'network' }"
              @click="isolationTab = 'network'"
            >
              <Network :size="15" aria-hidden="true" /> {{ m.home.isolationTabNetwork }}
            </button>
            <button
              type="button"
              role="tab"
              :aria-selected="isolationTab === 'vm'"
              :class="{ on: isolationTab === 'vm' }"
              @click="isolationTab = 'vm'"
            >
              <HardDrive :size="15" aria-hidden="true" /> {{ m.home.isolationTabVm }}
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
            <h2 class="section-title">{{ m.home.agentTitle }}<br /><em>{{ m.home.agentEmphasis }}</em></h2>
          </div>
          <p class="authority__lede">{{ m.home.agentLede }}</p>
        </div>

        <div class="authority__grid">
          <figure class="authority__figure">
            <div class="seg authority__seg" role="tablist" :aria-label="m.home.agentTabsAria">
              <button
                type="button"
                role="tab"
                :aria-selected="agentTab === 'approvals'"
                :class="{ on: agentTab === 'approvals' }"
                @click="agentTab = 'approvals'"
              >
                <ShieldCheck :size="15" aria-hidden="true" /> {{ m.home.agentTabApprovals }}
              </button>
              <button
                type="button"
                role="tab"
                :aria-selected="agentTab === 'cli'"
                :class="{ on: agentTab === 'cli' }"
                @click="agentTab = 'cli'"
              >
                <SquareTerminal :size="15" aria-hidden="true" /> {{ m.home.agentTabCli }}
              </button>
            </div>
            <Screenshot
              class="authority__shot"
              :file="agentShots[agentTab].shot"
              :alt="agentShots[agentTab].alt"
            />
            <figcaption>{{ agentShots[agentTab].caption }}</figcaption>
          </figure>

          <div class="rows authority__rows">
            <div v-for="(row, index) in agentRows" :key="index">
              <h3><component :is="row.icon" :size="18" aria-hidden="true" /> {{ row.title }}</h3>
              <p><RichText :text="row.body" /></p>
            </div>
            <div class="authority__cta">
              <NuxtLink class="more" :to="localePath('/ai')">
                {{ m.home.agentMore }} <ArrowRight :size="17" aria-hidden="true" />
              </NuxtLink>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section id="security" class="section section--alt" aria-labelledby="security-title">
      <div class="wrap split-feature security">
        <div>
          <h2 id="security-title" class="section-title">{{ m.home.securityTitle }}<br /><em>{{ m.home.securityEmphasis }}</em></h2>
          <p class="section-lede">{{ m.home.securityLede }}</p>
          <ul class="feature-points">
            <li v-for="(point, index) in m.home.securityPoints" :key="index">
              <strong>{{ point.lead }}</strong> {{ point.body }}
            </li>
          </ul>
          <NuxtLink class="more" :to="localePath('/security')">
            {{ m.home.securityMore }} <ArrowRight :size="17" aria-hidden="true" />
          </NuxtLink>
        </div>
        <div>
          <Screenshot
            file="settings-secrets.webp"
            :alt="m.home.securityShotAlt"
          />
          <p class="split-feature__caption">{{ m.home.securityShotCaption }}</p>
        </div>
      </div>
    </section>

    <UseCaseList />
    <DownloadSection />

    <FaqList :faqs="faqs" :title="m.home.faqTitle" />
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
  background: url('../assets/images/home-light.webp') center / 100% 100% no-repeat;
  mask-image:
    linear-gradient(black 62%, transparent),
    radial-gradient(ellipse 48% 105% at 50% 38%, transparent 47%, black 84%);
  mask-composite: intersect;
  pointer-events: none;
}

html[data-theme="dark"] .hero::before {
  background-image: url('../assets/images/home-dark.webp');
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

.authority__seg {
  background: rgba(255, 255, 255, 0.06);
  border-color: rgba(255, 255, 255, 0.14);
}

.authority__seg button {
  color: var(--muted);
}

.authority__seg button:hover {
  color: var(--text);
}

.authority__seg button.on {
  background: rgba(255, 255, 255, 0.14);
  color: #ffffff;
  box-shadow: none;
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
