<template>
  <section id="showcase" class="showcase" aria-label="Asura desktop app preview">
    <div class="showcase__frame">
      <WorkflowFilm />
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

html[data-theme="dark"] .showcase__frame {
  border-color: #56514b;
  box-shadow: 0 26px 64px -18px #000a, 0 0 0 5px #14141490, 0 0 0 6px #fff2;
}

@media (max-width: 1100px) {
  .showcase { width: 94%; margin-top: 32px; }
}
</style>
