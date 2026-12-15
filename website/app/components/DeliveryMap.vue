<script setup lang="ts">
import { Bike } from '@lucide/vue'

const { m } = useI18n()
defineProps<{ route: number, arrival: number }>()
</script>

<template>
  <div class="map">
    <svg viewBox="0 0 520 290" preserveAspectRatio="xMidYMid slice" width="100%" height="100%">
      <defs>
        <pattern id="blocks" width="84" height="66" patternUnits="userSpaceOnUse">
          <rect width="84" height="66" fill="var(--street, #fffcf5)" />
          <path fill="var(--block, #eae7df)" d="M2 2h46v24H2zM52 2h30v24H52zM2 30h27v34H2zM33 30h49v34H33z" />
          <path fill="var(--roof, #dfdcd5)" d="M6 5h16v6H6zM25 5h19v9H25zM36 54h22v6H36zM62 34h16v16H62z" />
        </pattern>
        <pattern id="trees" width="14" height="14" patternUnits="userSpaceOnUse">
          <rect width="14" height="14" fill="var(--park, #cadcb9)" />
          <circle cx="8" cy="6" r="2" fill="var(--tree, #bad2ab)" />
        </pattern>
        <path id="river" d="M182 -40C168 59 238 69 247 138S251 224 341 328" />
        <path id="trip" d="M113 187L150 187Q157 187 157 180V134Q157 127 164 127H278L330 84Q335 80 341 80H408" />
      </defs>
      <rect x="-150" y="-100" width="820" height="540" fill="url(#blocks)" />
      <path d="M-80 0H86L157 69V306H-80ZM282 126L493 -55H650V330H358Z" fill="url(#blocks)" transform="rotate(-14 300 120)" />
      <path fill="url(#trees)" d="M-20 128H52V187H-20ZM313 154l67 -17 18 70 -66 17ZM96 30h58v60H96ZM460 -20h74v65h-74ZM38 231l68 -17 10 40 -68 17Z" />
      <path d="M-80 230L157 127H278L474 -32M-30 32L157 127V320M0 187H293L545 124M134 -32L322 315M-50 296L590 139M408 -25V104L475 340" fill="none" stroke="var(--road, #fffdf7)" stroke-width="8" />
      <g fill="none">
        <use href="#river" stroke="var(--bank, #d3e1c6)" stroke-width="57" />
        <use href="#river" stroke="var(--water, #b0d9e5)" stroke-width="44" />
        <path d="M160 36H230M215 127H296M212 187H298M237 226L335 202" stroke="var(--road, #fffdf7)" stroke-width="9" />
      </g>
      <g fill="var(--label, #747970)" font-size="10" font-weight="650" letter-spacing="1.4" text-anchor="middle">
        <text x="80" y="75">WEST END</text>
        <text x="374" y="245">SOUTH BANK</text>
        <text x="342" y="32">OLD TOWN</text>
      </g>
      <g fill="none" stroke-linecap="round">
        <use href="#trip" stroke="var(--route-edge, #fff)" stroke-width="10" />
        <use href="#trip" stroke="#f95620" stroke-width="5.5" :style="{ clipPath: `inset(0 ${100 - route * 100}% 0 0)` }" />
      </g>
      <circle cx="113" cy="187" r="9" fill="#24231f" stroke="white" stroke-width="3" />
      <path d="M408 80S392 65 392 55a16 16 0 1 1 32 0c0 10-16 25-16 25" fill="#f95620" stroke="white" stroke-width="2.5" />
      <circle cx="408" cy="55" r="5" fill="white" />
      <g class="eta" transform="translate(210 71)">
        <path d="M8 0h77q8 0 8 8v18q0 8-8 8H54l-7 7-7-7H8q-8 0-8-8V8q0-8 8-8" fill="#22211e" />
        <text x="46" y="22" font-weight="700" font-size="14" text-anchor="middle" fill="white">{{ m.workflowFilm.eta }}</text>
      </g>
      <g :style="{ opacity: Math.min(1, arrival * 8), transform: `translate(${48 + 64 * arrival}px, ${215 - 28 * arrival}px)` }">
        <circle r="27" fill="#ff6229" opacity=".22" />
        <circle r="17" fill="#24231f" stroke="white" stroke-width="2" />
        <Bike x="-10" y="-10" :size="20" color="white" />
      </g>
    </svg>
  </div>
</template>

<style scoped>
.map { min-height: 0; position: relative; overflow: hidden; background: var(--block, #eae7df); }
html[data-theme="dark"] .map {
  --street: #485869;
  --block: #303c4a;
  --roof: #263240;
  --park: #30564e;
  --tree: #39705e;
  --road: #627183;
  --bank: #2e5459;
  --water: #1e405e;
  --label: #bdcdd7;
  --route-edge: #18212d;
}
.map > svg { position: absolute; inset: 0; }
.eta { filter: drop-shadow(0 3px 5px #1d1a1526); }
</style>
