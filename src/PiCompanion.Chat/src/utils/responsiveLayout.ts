export const ICON_RAIL_BREAKPOINT = 760
export const ICON_RAIL_WIDTH = 64
export const MIN_CONVERSATION_WIDTH = 600

export interface WorkspaceLayoutInput {
  viewportWidth: number
  sidebarCollapsed: boolean
  sidebarWidth: number
  inspectorWidth: number
  hasWorkspaceDirectory: boolean
  inspectorManuallyCollapsed: boolean
  inspectorAutoOpened: boolean
}

export interface WorkspaceLayoutState {
  isIconRail: boolean
  effectiveSidebarWidth: number
  inlineConversationWidthWithInspector: number
  inspectorAutoCollapsed: boolean
  inspectorCollapsed: boolean
  inspectorIsDrawer: boolean
  conversationWidth: number
}

export function resolveWorkspaceLayout(input: WorkspaceLayoutInput): WorkspaceLayoutState {
  const isIconRail = input.viewportWidth <= ICON_RAIL_BREAKPOINT
  const effectiveSidebarWidth = input.sidebarCollapsed
    ? 0
    : isIconRail
      ? ICON_RAIL_WIDTH
      : input.sidebarWidth
  const inlineConversationWidthWithInspector =
    input.viewportWidth - effectiveSidebarWidth - input.inspectorWidth
  const insufficientInlineSpace = inlineConversationWidthWithInspector < MIN_CONVERSATION_WIDTH
  const inspectorAutoCollapsed = !input.hasWorkspaceDirectory || insufficientInlineSpace
  const inspectorCollapsed =
    input.inspectorManuallyCollapsed || (inspectorAutoCollapsed && !input.inspectorAutoOpened)
  const inspectorIsDrawer = !inspectorCollapsed && insufficientInlineSpace
  const dockedInspectorWidth = inspectorCollapsed || inspectorIsDrawer ? 0 : input.inspectorWidth
  const conversationWidth = Math.max(
    0,
    input.viewportWidth - effectiveSidebarWidth - dockedInspectorWidth,
  )

  return {
    isIconRail,
    effectiveSidebarWidth,
    inlineConversationWidthWithInspector,
    inspectorAutoCollapsed,
    inspectorCollapsed,
    inspectorIsDrawer,
    conversationWidth,
  }
}
