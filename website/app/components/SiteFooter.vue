<script setup lang="ts">
import { releasesUrl, repoUrl } from '~/content/facts'
import { useLocalizedUseCases } from '~/content/use-cases'

const { m, fmt, localePath } = useI18n()
const { useCases } = useLocalizedUseCases()
const year = new Date().getFullYear()
</script>

<template>
  <footer class="footer">
    <div class="wrap footer__row">
      <div class="footer__brand">
        <AsuraLogo class="footer__logo" />
        <div>
          <div class="footer__name"><b>Asura</b></div>
          <p class="footer__tag">{{ m.footer.tagline }}</p>
        </div>
      </div>
      <nav class="footer__links" :aria-label="m.footer.useCasesHeading">
        <span class="footer__heading">{{ m.footer.useCasesHeading }}</span>
        <NuxtLink v-for="c in useCases" :key="c.slug" :to="localePath(`/for/${c.slug}`)">
          {{ c.label }}
        </NuxtLink>
      </nav>
      <nav class="footer__links" :aria-label="m.footer.productHeading">
        <span class="footer__heading">{{ m.footer.productHeading }}</span>
        <NuxtLink :to="localePath('/workspace')">{{ m.footer.workspacePanels }}</NuxtLink>
        <NuxtLink :to="localePath('/workspace#continuity')">{{ m.footer.sessionContinuity }}</NuxtLink>
        <NuxtLink :to="localePath('/workspace#isolation')">{{ m.footer.vpnsIsolation }}</NuxtLink>
        <NuxtLink :to="localePath('/ai')">{{ m.footer.aiSafety }}</NuxtLink>
        <NuxtLink :to="localePath('/security')">{{ m.footer.security }}</NuxtLink>
        <NuxtLink :to="localePath('/start#download')">{{ m.footer.download }}</NuxtLink>
      </nav>
      <nav class="footer__links" :aria-label="m.footer.projectHeading">
        <span class="footer__heading">{{ m.footer.projectHeading }}</span>
        <a :href="repoUrl">{{ m.footer.sourceOnGithub }}</a>
        <a :href="releasesUrl">{{ m.footer.releases }}</a>
        <a :href="`${repoUrl}/issues`">{{ m.footer.issues }}</a>
        <a :href="`${repoUrl}/blob/main/LICENSE`">{{ m.footer.license }}</a>
      </nav>
    </div>
    <div class="wrap footer__meta">
      <span>{{ fmt(m.footer.copyright, { year }) }}</span>
      <span>{{ m.footer.builtWith }}</span>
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
