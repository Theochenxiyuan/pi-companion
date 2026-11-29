<script setup lang="ts">
import { SwitchRoot, SwitchThumb } from 'reka-ui'
import { computed, useAttrs, useId, useSlots } from 'vue'

defineOptions({ inheritAttrs: false })

withDefaults(defineProps<{
  modelValue: boolean
  size?: 'sm' | 'md'
}>(), {
  size: 'md',
})

const emit = defineEmits<{
  'update:modelValue': [value: boolean]
}>()

const attrs = useAttrs()
const slots = useSlots()
const labelId = useId()
const hasLabel = computed(() => Boolean(slots.default))
const controlAttrs = computed(() => {
  const control: Record<string, unknown> = Object.fromEntries(
    Object.entries(attrs).filter(([name]) => name !== 'class' && name !== 'style'),
  )
  if (hasLabel.value && control['aria-label'] == null && control['aria-labelledby'] == null) {
    control['aria-labelledby'] = labelId
  }
  return control
})
</script>

<template>
  <component
    :is="hasLabel ? 'label' : 'span'"
    class="ui-switch-field"
    :class="[$attrs.class, { 'has-label': hasLabel }]"
    :style="$attrs.style"
  >
    <SwitchRoot
      v-bind="controlAttrs"
      :model-value="modelValue"
      class="ui-switch"
      :class="`ui-switch--${size}`"
      @update:model-value="emit('update:modelValue', $event)"
    >
      <SwitchThumb class="ui-switch-thumb" />
    </SwitchRoot>
    <span v-if="hasLabel" :id="labelId" class="ui-switch-label"><slot /></span>
  </component>
</template>
