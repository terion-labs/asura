<script setup lang="ts">
// Renders inline **bold**, `code`, and [label](linkKey) tokens from translated
// strings as real Vue elements (no v-html), preserving natural word order in
// every language.
const props = defineProps<{
  text: string
  links?: Record<string, string>
}>()

type Token =
  | { type: 'text'; value: string }
  | { type: 'strong'; value: string }
  | { type: 'code'; value: string }
  | { type: 'link'; label: string; to: string; external: boolean }

const tokens = computed<Token[]>(() => {
  const result: Token[] = []
  const pattern = /\*\*([^*]+)\*\*|`([^`]+)`|\[([^\]]+)\]\(([^)]+)\)/g
  let last = 0
  for (const match of props.text.matchAll(pattern)) {
    const index = match.index ?? 0
    if (index > last) {
      result.push({ type: 'text', value: props.text.slice(last, index) })
    }
    if (match[1] !== undefined) {
      result.push({ type: 'strong', value: match[1] })
    } else if (match[2] !== undefined) {
      result.push({ type: 'code', value: match[2] })
    } else if (match[3] !== undefined && match[4] !== undefined) {
      const target = props.links?.[match[4]] ?? match[4]
      result.push({
        type: 'link',
        label: match[3],
        to: target,
        external: /^https?:\/\//.test(target),
      })
    }
    last = index + match[0].length
  }
  if (last < props.text.length) {
    result.push({ type: 'text', value: props.text.slice(last) })
  }
  return result
})
</script>

<template>
  <template v-for="(token, index) in tokens" :key="index">
    <strong v-if="token.type === 'strong'">{{ token.value }}</strong>
    <code v-else-if="token.type === 'code'">{{ token.value }}</code>
    <a v-else-if="token.type === 'link' && token.external" :href="token.to">{{ token.label }}</a>
    <NuxtLink v-else-if="token.type === 'link'" :to="token.to">{{ token.label }}</NuxtLink>
    <template v-else>{{ token.value }}</template>
  </template>
</template>
