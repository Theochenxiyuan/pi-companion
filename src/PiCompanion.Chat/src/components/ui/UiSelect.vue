<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue'
import { t } from '@/i18n'
import { isImeComposing } from '@/utils/keyboard'

export interface UiSelectOption {
  value: string
  label: string
  group?: string
  tooltip?: string
  tone?: 'default' | 'danger'
}

const props = withDefaults(defineProps<{
  modelValue: string
  options: UiSelectOption[]
  ariaLabelText: string
  disabled?: boolean
  searchable?: boolean
  searchPlaceholder?: string
  emptyLabel?: string
  placement?: 'top' | 'bottom'
  align?: 'start' | 'end'
}>(), {
  disabled: false,
  searchable: false,
  searchPlaceholder: '',
  emptyLabel: '',
  placement: 'bottom',
  align: 'start',
})

const emit = defineEmits<{ 'update:modelValue': [value: string] }>()
const listboxId = useId()
const root = ref<HTMLElement | null>(null)
const trigger = ref<HTMLButtonElement | null>(null)
const menu = ref<HTMLElement | null>(null)
const searchInput = ref<HTMLInputElement | null>(null)
const open = ref(false)
const searchQuery = ref('')
const highlightedIndex = ref(-1)
const teleportTarget = ref<HTMLElement | string>('body')
const menuStyle = ref<Record<string, string>>({})
let typeaheadBuffer = ''
let typeaheadTimer = 0

const selectedLabel = computed(
  () => props.options.find((option) => option.value === props.modelValue)?.label ??
    (props.options.length ? props.modelValue : props.emptyLabel || t('暂无选项')),
)
const selectedTone = computed(
  () => props.options.find((option) => option.value === props.modelValue)?.tone ?? 'default',
)
const resolvedSearchPlaceholder = computed(() => props.searchPlaceholder || t('搜索'))

const groupedOptions = computed(() => {
  const groups: Array<{ label: string | null; options: UiSelectOption[] }> = []
  const query = searchQuery.value.trim().toLocaleLowerCase()
  const options = query
    ? props.options.filter(option => `${option.label} ${option.group ?? ''}`.toLocaleLowerCase().includes(query))
    : props.options
  for (const option of options) {
    const label = option.group ?? null
    let group = groups.find(candidate => candidate.label === label)
    if (!group) {
      group = { label, options: [] }
      groups.push(group)
    }
    group.options.push(option)
  }
  return groups
})

const flatOptions = computed(() => groupedOptions.value.flatMap(group => group.options))
const highlightedValue = computed(() => flatOptions.value[highlightedIndex.value]?.value ?? null)
const activeOptionId = computed(() =>
  highlightedIndex.value >= 0 && highlightedIndex.value < flatOptions.value.length
    ? optionElementId(highlightedIndex.value)
    : undefined,
)

function optionIndex(value: string) {
  return flatOptions.value.findIndex(option => option.value === value)
}

function optionElementId(index: number) {
  return `${listboxId}-opt-${index}`
}

function syncInitialHighlight(preferEnd = false) {
  const options = flatOptions.value
  if (!options.length) {
    highlightedIndex.value = -1
    return
  }
  const current = options.findIndex(option => option.value === props.modelValue)
  if (current >= 0) {
    highlightedIndex.value = current
    return
  }
  highlightedIndex.value = preferEnd ? options.length - 1 : 0
}

function scrollHighlightedIntoView() {
  if (!activeOptionId.value) return
  const element = document.getElementById(activeOptionId.value)
  element?.scrollIntoView?.({ block: 'nearest' })
}

function setHighlight(index: number) {
  const count = flatOptions.value.length
  if (!count) {
    highlightedIndex.value = -1
    return
  }
  highlightedIndex.value = Math.max(0, Math.min(index, count - 1))
  void nextTick(scrollHighlightedIntoView)
}

function moveHighlight(delta: number) {
  const count = flatOptions.value.length
  if (!count) return
  if (highlightedIndex.value < 0) {
    setHighlight(delta > 0 ? 0 : count - 1)
    return
  }
  setHighlight(highlightedIndex.value + delta)
}

function openMenu(preferEnd = false) {
  if (props.disabled) return
  if (!open.value) {
    teleportTarget.value = root.value?.closest<HTMLElement>(
      '.ui-dialog-content',
    ) ?? document.body
    syncInitialHighlight(preferEnd)
    open.value = true
  }
}

function closeMenu(restoreFocus = false) {
  if (!open.value) return
  open.value = false
  if (restoreFocus) {
    void nextTick(() => trigger.value?.focus())
  }
}

function toggle() {
  if (props.disabled) return
  if (open.value) {
    closeMenu(false)
    return
  }
  openMenu(false)
}

function select(value: string, restoreFocus = true) {
  emit('update:modelValue', value)
  closeMenu(restoreFocus)
}

function commitHighlighted() {
  const option = flatOptions.value[highlightedIndex.value] ?? flatOptions.value[0]
  if (!option) return
  select(option.value, true)
}

function handleTypeahead(key: string) {
  if (typeaheadTimer) window.clearTimeout(typeaheadTimer)
  typeaheadBuffer += key.toLocaleLowerCase()
  typeaheadTimer = window.setTimeout(() => {
    typeaheadBuffer = ''
    typeaheadTimer = 0
  }, 500)
  const options = flatOptions.value
  if (!options.length) return
  const start = highlightedIndex.value >= 0 ? highlightedIndex.value : 0
  for (let offset = 0; offset < options.length; offset += 1) {
    const candidateIndex = (start + offset) % options.length
    if (options[candidateIndex]?.label.toLocaleLowerCase().startsWith(typeaheadBuffer)) {
      setHighlight(candidateIndex)
      return
    }
  }
}

function handleTriggerKeydown(event: KeyboardEvent) {
  if (props.disabled || isImeComposing(event)) return
  if (!open.value) {
    if (event.key === 'ArrowDown' || event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      openMenu(false)
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      openMenu(true)
    }
    return
  }
  handleOpenNavigation(event, false)
}

function handleSearchKeydown(event: KeyboardEvent) {
  if (isImeComposing(event)) return
  handleOpenNavigation(event, true)
}

function handleOpenNavigation(event: KeyboardEvent, fromSearch: boolean) {
  switch (event.key) {
    case 'ArrowDown':
      event.preventDefault()
      moveHighlight(1)
      return
    case 'ArrowUp':
      event.preventDefault()
      moveHighlight(-1)
      return
    case 'Home':
      if (!fromSearch) {
        event.preventDefault()
        setHighlight(0)
      }
      return
    case 'End':
      if (!fromSearch) {
        event.preventDefault()
        setHighlight(flatOptions.value.length - 1)
      }
      return
    case 'Enter':
      event.preventDefault()
      commitHighlighted()
      return
    case ' ':
      if (!fromSearch) {
        event.preventDefault()
        commitHighlighted()
      }
      return
    case 'Escape':
      event.preventDefault()
      event.stopPropagation()
      closeMenu(true)
      return
    case 'Tab':
      closeMenu(false)
      return
    default:
      if (!fromSearch && event.key.length === 1 && !event.ctrlKey && !event.metaKey && !event.altKey) {
        handleTypeahead(event.key)
      }
  }
}

function closeFromOutside(event: PointerEvent) {
  const target = event.target as Node
  if (!root.value?.contains(target) && !menu.value?.contains(target)) open.value = false
}

function handleWindowKeydown(event: KeyboardEvent) {
  if (!open.value || isImeComposing(event)) return
  if (event.key === 'Escape') {
    // Captured on window so the open menu consumes Escape before any enclosing
    // dialog or app-level shortcut can treat it as "close everything".
    event.preventDefault()
    event.stopPropagation()
    const focusWasInside = Boolean(
      menu.value?.contains(document.activeElement) ||
      root.value?.contains(document.activeElement),
    )
    closeMenu(focusWasInside || document.activeElement === document.body)
    return
  }
  const active = document.activeElement
  if (active && menu.value?.contains(active) && active !== searchInput.value) {
    handleOpenNavigation(event, false)
  }
}

function updateMenuPosition() {
  if (!open.value || !root.value || !menu.value) return
  const triggerRect = root.value.getBoundingClientRect()
  const viewportWidth = window.innerWidth
  const viewportHeight = window.innerHeight
  const margin = 8
  const gap = 4
  const availableBelow = Math.max(0, viewportHeight - triggerRect.bottom - gap - margin)
  const availableAbove = Math.max(0, triggerRect.top - gap - margin)
  const desiredHeight = Math.min(320, (menu.value.scrollHeight || 318) + 2)
  const minimumUsefulHeight = Math.min(160, desiredHeight)
  const useTop = props.placement === 'top'
    ? availableAbove >= minimumUsefulHeight || availableAbove >= availableBelow
    : availableBelow < minimumUsefulHeight && availableAbove > availableBelow
  const availableHeight = useTop ? availableAbove : availableBelow
  const height = Math.min(desiredHeight, Math.max(72, availableHeight))
  const maximumHeight = Math.min(320, Math.max(72, availableHeight))
  const menuWidth = Math.min(
    Math.max(triggerRect.width, menu.value.offsetWidth),
    Math.max(0, viewportWidth - margin * 2),
  )
  const preferredLeft = props.align === 'end' ? triggerRect.right - menuWidth : triggerRect.left
  const left = Math.min(
    Math.max(margin, preferredLeft),
    Math.max(margin, viewportWidth - menuWidth - margin),
  )
  const top = useTop ? Math.max(margin, triggerRect.top - gap - height) : triggerRect.bottom + gap
  menuStyle.value = {
    top: `${Math.round(top)}px`,
    left: `${Math.round(left)}px`,
    minWidth: `${Math.round(triggerRect.width)}px`,
    maxWidth: `${Math.max(0, viewportWidth - margin * 2)}px`,
    maxHeight: `${Math.round(maximumHeight)}px`,
  }
}

function updateOpenMenuPosition() {
  if (open.value) updateMenuPosition()
}

watch(open, async (isOpen) => {
  if (!isOpen) {
    searchQuery.value = ''
    highlightedIndex.value = -1
    menuStyle.value = {}
    return
  }
  syncInitialHighlight(false)
  await nextTick()
  updateMenuPosition()
  if (props.searchable) {
    searchInput.value?.focus()
  }
  scrollHighlightedIntoView()
})

watch(flatOptions, (options) => {
  if (!open.value) return
  if (!options.length) {
    highlightedIndex.value = -1
    return
  }
  if (highlightedIndex.value < 0 || highlightedIndex.value >= options.length) {
    highlightedIndex.value = 0
  }
})

watch(() => props.disabled, (disabled) => {
  if (disabled) open.value = false
})

onMounted(() => {
  window.addEventListener('pointerdown', closeFromOutside)
  window.addEventListener('keydown', handleWindowKeydown, true)
  window.addEventListener('resize', updateOpenMenuPosition)
  window.addEventListener('scroll', updateOpenMenuPosition, true)
})

onBeforeUnmount(() => {
  if (typeaheadTimer) window.clearTimeout(typeaheadTimer)
  window.removeEventListener('pointerdown', closeFromOutside)
  window.removeEventListener('keydown', handleWindowKeydown, true)
  window.removeEventListener('resize', updateOpenMenuPosition)
  window.removeEventListener('scroll', updateOpenMenuPosition, true)
})
</script>

<template>
  <div
    ref="root"
    class="app-select"
    :class="{ open, 'opens-top': placement === 'top', 'align-end': align === 'end', 'danger-selected': selectedTone === 'danger' }"
  >
    <button
      ref="trigger"
      class="app-select-trigger"
      type="button"
      :disabled="disabled"
      :aria-label="ariaLabelText"
      aria-haspopup="listbox"
      :aria-expanded="open"
      :aria-controls="open ? listboxId : undefined"
      :aria-activedescendant="open && !searchable ? activeOptionId : undefined"
      @click="toggle"
      @keydown="handleTriggerKeydown"
    >
      <span>{{ selectedLabel }}</span>
      <svg viewBox="0 0 12 12" aria-hidden="true"><path d="m3 4.5 3 3 3-3" /></svg>
    </button>
    <Teleport :to="teleportTarget">
      <div
        v-if="open"
        :id="listboxId"
        ref="menu"
        class="app-select-menu"
        :class="{ searchable }"
        :style="menuStyle"
        role="listbox"
        :aria-label="ariaLabelText"
      >
        <input
          v-if="searchable"
          ref="searchInput"
          v-model="searchQuery"
          class="app-select-search"
          type="search"
          role="combobox"
          aria-autocomplete="list"
          :aria-expanded="open"
          :aria-controls="listboxId"
          :aria-activedescendant="activeOptionId"
          :placeholder="resolvedSearchPlaceholder"
          :aria-label="resolvedSearchPlaceholder"
          @keydown="handleSearchKeydown"
        />
        <div class="app-select-options">
          <section v-for="group in groupedOptions" :key="group.label ?? '__ungrouped'" class="app-select-group">
            <div v-if="group.label" class="app-select-group-label">{{ group.label }}</div>
            <button
              v-for="option in group.options"
              :id="optionElementId(optionIndex(option.value))"
              :key="option.value"
              class="app-select-option"
              :class="{
                selected: option.value === modelValue,
                highlighted: option.value === highlightedValue,
                danger: option.tone === 'danger',
              }"
              type="button"
              role="option"
              tabindex="-1"
              :title="option.tooltip"
              :aria-selected="option.value === modelValue"
              @mouseenter="setHighlight(optionIndex(option.value))"
              @click="select(option.value, true)"
            >
              <span>{{ option.label }}</span>
              <svg v-if="option.value === modelValue" viewBox="0 0 12 12" aria-hidden="true"><path d="m2.5 6 2.2 2.2L9.5 3.5" /></svg>
            </button>
          </section>
          <div v-if="!groupedOptions.length" class="app-select-empty">{{ t('没有匹配项') }}</div>
        </div>
      </div>
    </Teleport>
  </div>
</template>

<style scoped>
.app-select { position: relative; min-width: 0; }
.app-select-trigger {
  border: 1px solid var(--color-border-subtle); width: 100%; min-height: 29px; color: var(--color-text-secondary);
  cursor: pointer; background: var(--color-bg-subtle); border-radius: var(--radius-sm);
  display: flex; align-items: center; justify-content: space-between; gap: var(--space-2); padding: var(--space-1) var(--space-3) var(--space-1) var(--space-2);
  font-size: var(--font-size-body-sm); font-weight: var(--font-weight-regular);
}
.app-select-trigger:hover, .app-select.open .app-select-trigger { color: var(--color-text-primary); border-color: var(--color-border-strong); }
.app-select-trigger:focus-visible { border-color: var(--color-border-strong); outline: var(--focus-ring-width) solid var(--color-focus-ring); outline-offset: var(--focus-ring-offset); }
.app-select.danger-selected .app-select-trigger { border-color: var(--color-danger-border); color: var(--color-danger-text-strong); }
.app-select.danger-selected .app-select-trigger:hover, .app-select.danger-selected .app-select-trigger:focus-visible, .app-select.danger-selected.open .app-select-trigger {
  border-color: var(--color-danger-border-strong); color: var(--color-danger-text-strong);
}
.app-select-trigger:disabled { color: var(--color-text-tertiary); cursor: default; opacity: .7; }
.app-select-trigger > span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.app-select-trigger svg {
  fill: none; stroke: currentColor; stroke-width: 1.4px; stroke-linecap: round; stroke-linejoin: round;
  flex: none; width: 12px; height: 12px; transition: transform var(--motion-duration-fast) ease;
}
.app-select.open .app-select-trigger svg { transform: rotate(180deg); }
.app-select-menu {
  position: fixed; z-index: var(--z-index-control-popup); width: max-content;
  border: 1px solid var(--color-border-default); background: var(--color-bg-surface); border-radius: var(--radius-md); padding: var(--space-1);
  box-shadow: var(--shadow-popover); display: flex; max-height: min(320px, calc(100vh - 24px)); flex-direction: column;
}
.app-select-menu.searchable { min-width: min(220px, calc(100vw - 24px)); }
.app-select-search {
  box-sizing: border-box; width: calc(100% - 8px); flex: none; margin: var(--space-1) var(--space-1) var(--space-1); padding: var(--space-2) var(--space-2);
  border: 1px solid var(--color-border-subtle); border-radius: var(--radius-sm); background: var(--color-bg-subtle); color: var(--color-text-primary); font-size: var(--font-size-body-sm);
}
.app-select-search:focus { border-color: var(--color-border-strong); }
.app-select-search:focus-visible { outline: var(--focus-ring-width) solid var(--color-focus-ring); outline-offset: var(--focus-ring-offset); }
.app-select-options { min-height: 0; overflow-x: hidden; overflow-y: auto; }
.app-select-group + .app-select-group { margin-top: var(--space-1); padding-top: var(--space-1); border-top: 1px solid var(--color-border-subtle); }
.app-select-group-label { padding: var(--space-1) var(--space-2) var(--space-1); color: var(--color-text-secondary); font-size: var(--font-size-caption); font-weight: var(--font-weight-semibold); }
:global(:lang(en)) .app-select-group-label { letter-spacing: .025em; }
.app-select-option {
  border: 0; width: 100%; min-width: 94px; color: var(--color-text-secondary); cursor: pointer; text-align: left;
  background: transparent; border-radius: var(--radius-sm); display: flex; align-items: center; justify-content: space-between;
  gap: var(--space-3); padding: var(--space-2) var(--space-2); font-size: var(--font-size-body-sm);
}
.app-select-option:hover, .app-select-option.highlighted, .app-select-option.selected { color: var(--color-text-primary); background: var(--color-bg-hover); }
.app-select-option.highlighted { box-shadow: inset 0 0 0 1px var(--color-border-strong); }
.app-select-option.danger { color: var(--color-danger-text); }
.app-select-option.danger:hover, .app-select-option.danger.highlighted, .app-select-option.danger.selected { color: var(--color-danger-text-strong); background: var(--color-danger-surface); }
.app-select-empty { padding: var(--space-3) var(--space-2); color: var(--color-text-tertiary); font-size: var(--font-size-caption); text-align: center; }
.app-select-option svg {
  fill: none; stroke: currentColor; stroke-width: 1.6px; stroke-linecap: round; stroke-linejoin: round;
  flex: none; width: 12px; height: 12px;
}
</style>
