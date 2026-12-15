// The playhead also drives scrubbing and the reduced-motion poster.
export function useFilm(stage: Ref<HTMLElement | undefined>, duration: number) {
  const time = ref(0)
  const paused = ref(false)
  const reduced = ref(false)
  const visible = ref(false)
  const foreground = ref(true)
  const finished = computed(() => time.value >= duration)
  // Both scenes hold their result before the end. Dim only the changing
  // content over the seam, leaving the transport and frame in place.
  const wrapped = ref(false)
  const sceneOpacity = computed(() => {
    if (reduced.value || paused.value) return 1
    return Math.min(wrapped.value ? time.value / 200 : 1, (duration - time.value) / 200)
  })
  const playing = computed(() => !paused.value && !finished.value && visible.value && foreground.value)

  function toggle() {
    if (finished.value) {
      wrapped.value = false
      time.value = 0
      paused.value = false
    } else {
      paused.value = !paused.value
    }
  }

  let frame = 0
  watch(playing, (run) => {
    cancelAnimationFrame(frame)
    if (!run) return
    let previous = performance.now()
    function advance(now: number) {
      const next = time.value + Math.max(0, now - previous)
      if (next >= duration && !reduced.value) wrapped.value = true
      time.value = reduced.value ? Math.min(duration, next) : next % duration
      previous = now
      if (playing.value) frame = requestAnimationFrame(advance)
    }
    frame = requestAnimationFrame(advance)
  })

  const visibility = () => { foreground.value = !document.hidden }
  const preference = (event: MediaQueryList | MediaQueryListEvent) => {
    reduced.value = event.matches
    if (reduced.value) paused.value = true
  }
  let observer: IntersectionObserver
  let motion: MediaQueryList
  onMounted(() => {
    motion = matchMedia('(prefers-reduced-motion: reduce)')
    preference(motion)
    motion.addEventListener('change', preference)
    visibility()
    document.addEventListener('visibilitychange', visibility)
    observer = new IntersectionObserver(([entry]) => {
      if (!entry) return
      // A landscape phone may never fit half of the stacked workspace.
      const shortViewport = (entry.rootBounds?.height ?? innerHeight) < entry.boundingClientRect.height / 2
      visible.value = entry.intersectionRatio >= (shortViewport ? 0.25 : 0.5)
    }, { threshold: [0.25, 0.5] })
    observer.observe(stage.value!)
  })
  onBeforeUnmount(() => {
    cancelAnimationFrame(frame)
    observer.disconnect()
    motion.removeEventListener('change', preference)
    document.removeEventListener('visibilitychange', visibility)
  })

  return { time, paused, reduced, finished, toggle, sceneOpacity }
}
