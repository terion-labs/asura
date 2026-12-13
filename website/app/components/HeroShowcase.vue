<template>
  <section id="showcase" class="wrap showcase" aria-label="Asura desktop app preview">
    <div class="showcase__frame">
      <WorkflowFilm />
    </div>
  </section>
</template>

<style scoped>
.showcase__frame {
  border: 1px solid var(--line);
  border-radius: 7px;
  background: #141416;
  box-shadow: 0 24px 72px -30px #04102199;
}

.showcase__frame :deep(.film) { overflow: hidden; border-radius: 6px; }
</style>
