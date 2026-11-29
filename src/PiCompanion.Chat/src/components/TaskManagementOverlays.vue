<script setup lang="ts">
import { UiButton, UiDialog, UiFloatingMenu, UiInput, UiMenuItem } from '@/components/ui'
import type { TaskConfirmation, TaskContextMenu } from '@/composables/useTaskManagement'
import type { TaskHistoryEntry } from '@/types/bridge'
import { activeTaskStatuses } from '@/utils/taskStatus'
import { t } from '@/i18n'

withDefaults(defineProps<{
  contextMenu: TaskContextMenu | null
  renameTarget: TaskHistoryEntry | null
  renamePending?: boolean
  renameError?: string
  confirmation: TaskConfirmation | null
  confirmPending?: boolean
  confirmError?: string
  confirmTitle: string
  confirmDescription: string
}>(), {
  renamePending: false,
  renameError: '',
  confirmPending: false,
  confirmError: '',
})

const renameTitle = defineModel<string>('renameTitle', { required: true })

defineEmits<{
  closeContextMenu: []
  openRename: []
  requestAction: [kind: 'recycle' | 'delete-permanently', task: TaskHistoryEntry]
  restoreTask: [task: TaskHistoryEntry]
  dismissRename: []
  submitRename: []
  dismissConfirmation: []
  confirmAction: []
}>()
</script>

<template>
  <UiFloatingMenu
    :open="Boolean(contextMenu)"
    :x="contextMenu?.x ?? 0"
    :y="contextMenu?.y ?? 0"
    content-class="task-context-menu"
    :aria-label="t('任务操作')"
    :return-focus-to="contextMenu?.returnFocusTo ?? null"
    @close="$emit('closeContextMenu')"
  >
    <template v-if="contextMenu && !contextMenu.recycled">
      <UiMenuItem @select="$emit('openRename')">{{ t('重命名操作') }}</UiMenuItem>
      <UiMenuItem
        danger
        :disabled="activeTaskStatuses.includes(contextMenu.task.status)"
        @select="$emit('requestAction', 'recycle', contextMenu.task)"
      >{{ t('移入回收站') }}</UiMenuItem>
    </template>
    <template v-else-if="contextMenu">
      <UiMenuItem @select="$emit('restoreTask', contextMenu.task)">{{ t('恢复') }}</UiMenuItem>
      <UiMenuItem danger @select="$emit('requestAction', 'delete-permanently', contextMenu.task)">{{ t('永久删除') }}</UiMenuItem>
    </template>
  </UiFloatingMenu>

  <UiDialog
    v-if="renameTarget"
    as="form"
    :title="t('重命名任务')"
    overlay-class="dialog-backdrop"
    content-class="task-dialog"
    :close-on-backdrop="!renamePending"
    :close-on-escape="!renamePending"
    @close="$emit('dismissRename')"
    @submit.prevent="$emit('submitRename')"
  >
      <h2>{{ t('重命名任务') }}</h2>
      <UiInput
        v-model="renameTitle"
        maxlength="120"
        autofocus
        :disabled="renamePending"
        :aria-label="t('任务名称')"
        :aria-invalid="Boolean(renameError) || undefined"
        :aria-describedby="renameError ? 'rename-task-error' : undefined"
      />
      <p v-if="renameError" id="rename-task-error" class="dialog-inline-error" role="alert">{{ renameError }}</p>
      <div class="dialog-actions">
        <UiButton type="button" :disabled="renamePending" @click="$emit('dismissRename')">{{ t('取消') }}</UiButton>
        <UiButton class="primary" type="submit" :disabled="renamePending || !renameTitle.trim()" :loading="renamePending">
          {{ t(renamePending ? '保存中…' : '保存') }}
        </UiButton>
      </div>
  </UiDialog>

  <UiDialog
    v-if="confirmation"
    :title="confirmTitle"
    :description="confirmDescription"
    overlay-class="dialog-backdrop"
    content-class="task-dialog"
    alert
    :close-on-backdrop="!confirmPending"
    :close-on-escape="!confirmPending"
    @close="$emit('dismissConfirmation')"
  >
      <h2>{{ confirmTitle }}</h2>
      <p>{{ confirmDescription }}</p>
      <p v-if="confirmError" class="dialog-inline-error" role="alert">{{ confirmError }}</p>
      <div class="dialog-actions">
        <UiButton type="button" :disabled="confirmPending" @click="$emit('dismissConfirmation')">{{ t('取消') }}</UiButton>
        <UiButton class="danger-action" type="button" :disabled="confirmPending" :loading="confirmPending" @click="$emit('confirmAction')">
          {{ t(confirmation.kind === 'recycle' ? '移入回收站' : '永久删除') }}
        </UiButton>
      </div>
  </UiDialog>
</template>
