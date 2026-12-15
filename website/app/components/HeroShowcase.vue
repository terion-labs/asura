<script setup lang="ts">
const { m } = useI18n()
</script>

<template>
  <section id="showcase" class="wrap showcase" :aria-label="m.workflowFilm.showcaseAria">
    <div class="window-frame">
      <WorkflowFilm />
    </div>
  </section>
</template>

<style scoped>
.showcase {
  container-type: inline-size;
  --window-shadow: 0 24px 72px -30px #0009;
}
</style>
