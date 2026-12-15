<script setup lang="ts">
import { X, ZoomIn, ZoomOut } from '@lucide/vue'

const props = defineProps<{ file: string; alt: string; priority?: boolean }>()
const { m, fmt } = useI18n()
const base = useRuntimeConfig().app.baseURL
const src = computed(() => `${base}shots/${props.file}`)
const trigger = useTemplateRef('trigger')
const dialog = useTemplateRef('dialog')
const viewport = useTemplateRef('viewport')
const visible = ref(false)
const zoomed = ref(false)

async function openPreview() {
  zoomed.value = false
  visible.value = true
  await nextTick()
  dialog.value?.showModal()
}

function closePreview() {
  // The browser may deliver a previous close event after a quick reopen.
  if (dialog.value?.open) return
  visible.value = false
  trigger.value?.focus({ preventScroll: true })
}

async function toggleZoom(event?: MouseEvent) {
  const frame = viewport.value!
  const x = event ? event.offsetX / (event.target as HTMLImageElement).width : 0.5
  const y = event ? event.offsetY / (event.target as HTMLImageElement).height : 0.5
  zoomed.value = !zoomed.value
  await nextTick()
  frame.scrollLeft = frame.scrollWidth * x - frame.clientWidth / 2
  frame.scrollTop = frame.scrollHeight * y - frame.clientHeight / 2
}
</script>

<template>
  <div class="shot">
    <button
      ref="trigger"
      type="button"
      class="trigger window-frame"
      aria-haspopup="dialog"
      :aria-label="fmt(m.screenshot.enlargeAria, { alt })"
      @click="openPreview"
    >
      <Transition name="shotswap" mode="out-in">
        <img :key="file" :src="src" :alt="alt" width="1760" height="1100" :fetchpriority="priority ? 'high' : 'auto'" />
      </Transition>
    </button>

    <dialog
      v-if="visible"
      ref="dialog"
      class="preview"
      :aria-label="m.screenshot.previewAria"
      @click.self="dialog?.close()"
      @close="closePreview"
    >
      <div class="controls">
        <button type="button" :aria-label="zoomed ? m.screenshot.zoomOutAria : m.screenshot.zoomInAria" @click="toggleZoom()">
          <component :is="zoomed ? ZoomOut : ZoomIn" :size="20" />
        </button>
        <button type="button" :aria-label="m.screenshot.closePreviewAria" autofocus @click="dialog?.close()">
          <X :size="22" />
        </button>
      </div>
      <div
        ref="viewport"
        class="viewport"
        :class="{ zoomed }"
        tabindex="0"
        @click.self="dialog?.close()"
      >
        <img :src="src" :alt="alt" width="1760" height="1100" @click="toggleZoom" />
      </div>
    </dialog>
  </div>
</template>

<style scoped>
.shot { width: 100%; container-type: inline-size; }

.trigger {
  display: block;
  /* Reserve the image area during swaps, excluding the frame on both axes. */
  box-sizing: content-box;
  width: calc(100% - 2px);
  aspect-ratio: 8 / 5;
  padding: 0;
  cursor: zoom-in;
}

.trigger:focus-visible { outline: 3px solid var(--orange); outline-offset: -3px; }
.trigger img { width: 100%; height: auto; }

.shotswap-enter-active { transition: opacity .35s ease, transform .35s ease; }
.shotswap-leave-active { transition: opacity .15s ease; }
.shotswap-enter-from { opacity: 0; transform: scale(1.012); }
.shotswap-leave-to { opacity: 0; }

:global(html:has(.preview[open])) { overflow: hidden; }

.preview {
  width: 100%;
  height: 100dvh;
  max-width: none;
  max-height: none;
  border: 0;
  padding: 0;
  background: transparent;
  color: white;
}

.preview::backdrop {
  background: rgb(10 10 10 / 88%);
  backdrop-filter: blur(10px);
}

.controls {
  position: absolute;
  top: max(12px, env(safe-area-inset-top));
  right: max(16px, env(safe-area-inset-right));
  display: flex;
  gap: 8px;
}

.controls button {
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  border: 1px solid #ffffff36;
  border-radius: 50%;
  background: #ffffff12;
}

.controls button:hover { background: #ffffff2e; }

.viewport {
  position: absolute;
  inset: max(68px, calc(env(safe-area-inset-top) + 56px)) 2vw max(32px, env(safe-area-inset-bottom));
  display: flex;
  overflow: auto;
  overscroll-behavior: contain;
  cursor: zoom-out;
}

.viewport img {
  flex: none;
  margin: auto;
  width: auto;
  height: auto;
  max-height: 100%;
  cursor: zoom-in;
}

.zoomed img {
  width: max(1760px, 135vw);
  max-width: none;
  max-height: none;
  cursor: zoom-out;
}
</style>
