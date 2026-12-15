<script setup lang="ts">
const { locale } = useI18n()

useHead({
  htmlAttrs: {
    lang: () => locale.value.code,
  },
})
</script>

<template>
  <div class="site">
    <SiteHeader />
    <NuxtPage />
    <SiteFooter />
  </div>
</template>
