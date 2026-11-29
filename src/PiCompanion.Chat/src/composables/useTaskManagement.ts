import { computed, ref } from 'vue'
import { postBridgeMessage } from '@/bridge'
import { useTaskStore } from '@/stores/task'
import type { TaskHistoryEntry } from '@/types/bridge'
import { t } from '@/i18n'

export type MainView = 'chat' | 'history' | 'skills' | 'templates' | 'scheduled'
export type ConfirmAction = 'recycle' | 'delete-permanently'

export interface TaskContextMenu {
  x: number
  y: number
  task: TaskHistoryEntry
  recycled: boolean
  returnFocusTo?: HTMLElement | null
}

export interface TaskConfirmation {
  kind: ConfirmAction
  task?: TaskHistoryEntry
}

export function useTaskManagement() {
  const store = useTaskStore()
  const mainView = ref<MainView>('chat')
  const historySearch = ref('')
  const historyStatus = ref('all')
  const taskContextMenu = ref<TaskContextMenu | null>(null)
  const renameTaskTarget = ref<TaskHistoryEntry | null>(null)
  const renameTitle = ref('')
  const renamePending = ref(false)
  const renameError = ref('')
  const confirmAction = ref<TaskConfirmation | null>(null)
  const confirmPending = ref(false)
  const confirmError = ref('')

  const confirmDialogTitle = computed(() => {
    if (confirmAction.value?.kind === 'recycle') return t('移入回收站？')
    if (confirmAction.value?.kind === 'delete-permanently') return t('永久删除这项任务？')
    return ''
  })

  const confirmDialogDescription = computed(() => {
    if (confirmAction.value?.kind === 'recycle') return t('任务及完整会话会保留在回收站中，之后可以恢复。')
    if (confirmAction.value?.kind === 'delete-permanently') return t('任务、会话和运行记录将被永久删除，此操作无法撤销。')
    return ''
  })

  function openTaskContextMenu(event: MouseEvent | KeyboardEvent, task: TaskHistoryEntry, recycled = false) {
    const menuWidth = 156
    const menuHeight = 84
    const viewportPadding = 8
    const targetElement = (event.currentTarget as HTMLElement | null) ?? (event.target as HTMLElement | null)
    const isPointerEvent = 'clientX' in event && (event.clientX > 0 || event.clientY > 0)
    const anchorRect = !isPointerEvent ? targetElement?.getBoundingClientRect() : null
    const rawX = isPointerEvent
      ? event.clientX
      : anchorRect ? anchorRect.left + Math.min(24, anchorRect.width / 2) : viewportPadding
    const rawY = isPointerEvent
      ? event.clientY
      : anchorRect ? anchorRect.bottom + 4 : viewportPadding
    taskContextMenu.value = {
      x: Math.max(viewportPadding, Math.min(rawX, window.innerWidth - menuWidth - viewportPadding)),
      y: Math.max(viewportPadding, Math.min(rawY, window.innerHeight - menuHeight - viewportPadding)),
      task,
      recycled,
      returnFocusTo: targetElement,
    }
  }

  function closeTaskContextMenu() {
    taskContextMenu.value = null
  }

  function showMainView(view: MainView) {
    mainView.value = view
    historySearch.value = ''
    historyStatus.value = 'all'
    closeTaskContextMenu()
  }

  function openRenameTask() {
    const task = taskContextMenu.value?.task
    if (!task) return
    renameTaskTarget.value = task
    renameTitle.value = task.title
    renamePending.value = false
    renameError.value = ''
    closeTaskContextMenu()
  }

  function dismissRenameTask() {
    if (renamePending.value) return
    renameTaskTarget.value = null
    renameError.value = ''
  }

  function submitRenameTask() {
    const task = renameTaskTarget.value
    const title = renameTitle.value.trim()
    if (!task || !title || renamePending.value) return
    renameError.value = ''
    const posted = postBridgeMessage('RenameTask', { taskId: task.id, title })
    if (!posted) {
      renameTaskTarget.value = null
      return
    }
    renamePending.value = true
  }

  function requestTaskAction(kind: ConfirmAction, task?: TaskHistoryEntry) {
    confirmAction.value = { kind, task }
    confirmPending.value = false
    confirmError.value = ''
    closeTaskContextMenu()
  }

  function dismissConfirmation() {
    if (confirmPending.value) return
    confirmAction.value = null
    confirmError.value = ''
  }

  function confirmTaskManagementAction() {
    const action = confirmAction.value
    if (!action || confirmPending.value) return
    confirmError.value = ''
    let posted = false
    if (action.kind === 'recycle' && action.task) {
      posted = postBridgeMessage('MoveTaskToRecycleBin', { taskId: action.task.id })
    } else if (action.kind === 'delete-permanently' && action.task) {
      posted = postBridgeMessage('DeleteTaskPermanently', { taskId: action.task.id })
    }
    if (!posted) {
      confirmAction.value = null
      return
    }
    confirmPending.value = true
  }

  function settlePendingTaskMutation() {
    if (renamePending.value) {
      renamePending.value = false
      renameError.value = ''
      renameTaskTarget.value = null
    }
    if (confirmPending.value) {
      confirmPending.value = false
      confirmError.value = ''
      confirmAction.value = null
    }
  }

  function failPendingTaskMutation(message: string) {
    let handled = false
    if (renamePending.value) {
      renamePending.value = false
      renameError.value = message
      handled = true
    }
    if (confirmPending.value) {
      confirmPending.value = false
      confirmError.value = message
      handled = true
    }
    return handled
  }

  function restoreTask(task: TaskHistoryEntry) {
    postBridgeMessage('RestoreTaskFromRecycleBin', { taskId: task.id })
    closeTaskContextMenu()
  }

  function selectTask(taskId: string) {
    mainView.value = 'chat'
    if (store.currentTask?.id === taskId) return
    postBridgeMessage('SelectTask', { taskId })
  }

  return {
    mainView,
    historySearch,
    historyStatus,
    taskContextMenu,
    renameTaskTarget,
    renameTitle,
    renamePending,
    renameError,
    confirmAction,
    confirmPending,
    confirmError,
    confirmDialogTitle,
    confirmDialogDescription,
    openTaskContextMenu,
    closeTaskContextMenu,
    showMainView,
    openRenameTask,
    dismissRenameTask,
    submitRenameTask,
    requestTaskAction,
    dismissConfirmation,
    confirmTaskManagementAction,
    settlePendingTaskMutation,
    failPendingTaskMutation,
    restoreTask,
    selectTask,
  }
}
