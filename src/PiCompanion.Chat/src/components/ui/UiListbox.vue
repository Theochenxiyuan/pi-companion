<script setup lang="ts">
defineProps<{
  ariaLabel?: string
}>()
</script>

<template>
  <div role="listbox" :aria-label="ariaLabel || undefined">
    <slot />
  </div>
</template>
