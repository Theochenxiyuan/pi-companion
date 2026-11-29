<script setup lang="ts">
import {
  DropdownMenuContent,
  DropdownMenuPortal,
  DropdownMenuRoot,
  DropdownMenuTrigger,
} from 'reka-ui'
import type { HTMLAttributes } from 'vue'

defineOptions({ inheritAttrs: false })

const props = withDefaults(defineProps<{
  open: boolean
  x: number
  y: number
  contentClass?: HTMLAttributes['class']
  ariaLabel?: string
  returnFocusTo?: HTMLElement | null
}>(), {
  contentClass: '',
  ariaLabel: '',
  returnFocusTo: null,
})

const emit = defineEmits<{
  close: []
}>()

function handleOpenChange(nextOpen: boolean) {
  if (!nextOpen) emit('close')
}

function handleEscapeKeyDown(event: KeyboardEvent) {
  event.stopPropagation()
}

function handleCloseAutoFocus(event: Event) {
  if (props.returnFocusTo && props.returnFocusTo.isConnected) {
    event.preventDefault()
    props.returnFocusTo.focus()
  }
}
</script>

<template>
  <DropdownMenuRoot :open="open" :modal="false" @update:open="handleOpenChange">
    <DropdownMenuTrigger as-child>
      <span
        class="ui-floating-menu-anchor"
        aria-hidden="true"
        tabindex="-1"
        :style="{ left: `${x}px`, top: `${y}px` }"
      />
    </DropdownMenuTrigger>
    <DropdownMenuPortal>
      <DropdownMenuContent
        v-if="open"
        v-bind="$attrs"
        class="ui-menu-content ui-floating-menu-content"
        :class="contentClass"
        :aria-label="ariaLabel || undefined"
        side="bottom"
        align="start"
        :side-offset="0"
        :collision-padding="8"
        @escape-key-down="handleEscapeKeyDown"
        @close-auto-focus="handleCloseAutoFocus"
      >
        <slot />
      </DropdownMenuContent>
    </DropdownMenuPortal>
  </DropdownMenuRoot>
</template>
