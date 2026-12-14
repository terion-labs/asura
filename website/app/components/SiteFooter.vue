<script setup lang="ts">
import { releasesUrl, repoUrl } from '~/content/facts'
import { useCases } from '~/content/use-cases'

const year = new Date().getFullYear()
</script>

<template>
  <footer class="footer">
    <div class="wrap footer__row">
      <div class="footer__brand">
        <AsuraLogo class="footer__logo" />
        <div>
          <div class="footer__name"><b>Asura</b></div>
          <p class="footer__tag">Native desktop workspace for terminals, servers, and developer tools.</p>
        </div>
      </div>
      <nav class="footer__links" aria-label="Use Cases">
        <span class="footer__heading">Use Cases</span>
        <NuxtLink v-for="c in useCases" :key="c.slug" :to="`/for/${c.slug}`">
          {{ c.label }}
        </NuxtLink>
      </nav>
      <nav class="footer__links" aria-label="Product">
        <span class="footer__heading">Product</span>
        <NuxtLink to="/workspace">Workspace &amp; Panels</NuxtLink>
        <NuxtLink to="/workspace#continuity">Session Continuity</NuxtLink>
        <NuxtLink to="/workspace#isolation">VPNs &amp; VM Isolation</NuxtLink>
        <NuxtLink to="/ai">AI &amp; Safety</NuxtLink>
        <NuxtLink to="/#security">Security</NuxtLink>
        <NuxtLink to="/start#download">Download</NuxtLink>
      </nav>
      <nav class="footer__links" aria-label="Project">
        <span class="footer__heading">Project</span>
        <a :href="repoUrl">Source on GitHub</a>
        <a :href="releasesUrl">Releases</a>
        <a :href="`${repoUrl}/issues`">Issues</a>
        <a :href="`${repoUrl}/blob/main/LICENSE`">AGPL-3.0-only</a>
      </nav>
    </div>
    <div class="wrap footer__meta">
      <span>© {{ year }} Terion Labs</span>
      <span>Built natively with .NET 10, Avalonia, libghostty-vt, and Chromium.</span>
    </div>
  </footer>
</template>

<style scoped>
.footer {
  border-top: 1px solid var(--line-soft);
  padding: 56px 0 40px;
  background: var(--bg-alt);
}

.footer__row {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 32px;
  flex-wrap: wrap;
}

.footer__brand { display: flex; gap: 12px; align-items: flex-start; max-width: 280px; }
.footer__logo { width: 30px; height: 24px; color: var(--orange); margin-top: 3px; flex-shrink: 0; }
.footer__name { font-size: 16px; }
.footer__name b { font-weight: 700; }
.footer__tag { color: var(--faint); font-size: 13.5px; margin-top: 4px; }

.footer__links {
  display: flex;
  flex-direction: column;
  gap: 10px;
  font-size: 13.5px;
}

.footer__heading {
  font-family: var(--mono);
  font-size: 11px;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: var(--faint);
  margin-bottom: 4px;
}

.footer__links a { color: var(--muted); text-decoration: none; }
.footer__links a:hover { color: var(--text); }

.footer__meta {
  display: flex;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
  margin-top: 40px;
  color: var(--faint);
  font-size: 12.5px;
}
</style>
