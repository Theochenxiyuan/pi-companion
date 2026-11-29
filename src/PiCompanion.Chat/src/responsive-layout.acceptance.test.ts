import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import {
  ICON_RAIL_WIDTH,
  MIN_CONVERSATION_WIDTH,
  resolveWorkspaceLayout,
} from './utils/responsiveLayout'
import { readGlobalStyles } from './test/readGlobalStyles'

const styles = readGlobalStyles()
const settingsModal = readFileSync(
  resolve(process.cwd(), 'src/components/SettingsModal.vue'),
  'utf8',
)

describe('responsive management layouts', () => {
  it('collapses the skill grid and management controls based on available content width', () => {
    expect(styles).toContain('.management-main { container-type: inline-size;')
    expect(styles).toContain('.management-controls { display: grid; grid-template-columns: minmax(0, 520px) 160px auto;')
    expect(styles).not.toContain('minmax(280px, 520px)')
    expect(styles).toContain('@container (max-width: 740px)')
    const contentWidthRules = styles.slice(
      styles.indexOf('@container (max-width: 740px)'),
      styles.indexOf('@container (max-width: 500px)'),
    )
    expect(contentWidthRules).toContain(
      '.management-controls { grid-template-columns: minmax(0, 1fr) auto; }',
    )
    expect(contentWidthRules).toContain(
      '.skills-grid { grid-template-columns: minmax(0, 1fr); }',
    )
    expect(contentWidthRules).toContain(
      '.skills-controls { grid-template-columns: repeat(2, minmax(0, 1fr)); }',
    )

    const mediumViewportRules = styles.slice(
      styles.indexOf('@media (max-width: 760px)'),
      styles.indexOf('@media (max-width: 520px)'),
    )
    expect(mediumViewportRules).not.toContain('.management-controls')
    expect(mediumViewportRules).not.toContain('.new-task:not(:focus)')
    expect(mediumViewportRules).not.toContain('.inspector-toggle { display: none; }')

    const narrowViewportRules = styles.slice(
      styles.indexOf('@media (max-width: 520px)'),
      styles.indexOf('@container (max-width: 720px)'),
    )
    expect(narrowViewportRules).not.toContain('.skills-grid')
    expect(narrowViewportRules).not.toContain('.management-controls')
  })

  it('keeps topbar path shrinkable, toasts below the topbar, and settings model inputs fluid', () => {
    expect(styles).toContain('.location-path { display: flex; min-width: 0; max-width: min(560px, 100%);')
    expect(styles).toContain('.workspace-location-menu { position: relative; min-width: 0; width: fit-content; max-width: min(560px, 100%); }')
    expect(styles).toMatch(/\.app-toast-stack\s*\{[^}]*top:\s*68px;/u)
    expect(settingsModal).toContain('width: min(360px, 100%);')
  })

  it('never shrinks the conversation area below the minimum width when the inspector opens', () => {
    const scenarios = [
      { viewportWidth: 1440, sidebarCollapsed: false, sidebarWidth: 232, inspectorWidth: 340 },
      { viewportWidth: 1240, sidebarCollapsed: false, sidebarWidth: 420, inspectorWidth: 340 },
      { viewportWidth: 940, sidebarCollapsed: false, sidebarWidth: 232, inspectorWidth: 340 },
      { viewportWidth: 940, sidebarCollapsed: true, sidebarWidth: 232, inspectorWidth: 340 },
      { viewportWidth: 760, sidebarCollapsed: false, sidebarWidth: 232, inspectorWidth: 340 },
      { viewportWidth: 640, sidebarCollapsed: false, sidebarWidth: 232, inspectorWidth: 340 },
    ]

    for (const scenario of scenarios) {
      const openState = resolveWorkspaceLayout({
        ...scenario,
        hasWorkspaceDirectory: true,
        inspectorManuallyCollapsed: false,
        inspectorAutoOpened: true,
      })

      expect(openState.inspectorCollapsed).toBe(false)
      if (!openState.inspectorIsDrawer) {
        expect(openState.conversationWidth).toBeGreaterThanOrEqual(MIN_CONVERSATION_WIDTH)
      } else {
        const expectedSidebar = scenario.sidebarCollapsed
          ? 0
          : scenario.viewportWidth <= 760
            ? ICON_RAIL_WIDTH
            : scenario.sidebarWidth
        expect(openState.conversationWidth).toBe(scenario.viewportWidth - expectedSidebar)
      }
    }

    const narrow940 = resolveWorkspaceLayout({
      viewportWidth: 940,
      sidebarCollapsed: false,
      sidebarWidth: 232,
      inspectorWidth: 340,
      hasWorkspaceDirectory: true,
      inspectorManuallyCollapsed: false,
      inspectorAutoOpened: true,
    })
    expect(narrow940.inspectorIsDrawer).toBe(true)
    expect(narrow940.conversationWidth).toBe(708)

    const narrow940SidebarHidden = resolveWorkspaceLayout({
      viewportWidth: 940,
      sidebarCollapsed: true,
      sidebarWidth: 232,
      inspectorWidth: 340,
      hasWorkspaceDirectory: true,
      inspectorManuallyCollapsed: false,
      inspectorAutoOpened: false,
    })
    expect(narrow940SidebarHidden.inspectorIsDrawer).toBe(false)
    expect(narrow940SidebarHidden.inspectorCollapsed).toBe(false)
    expect(narrow940SidebarHidden.conversationWidth).toBe(600)
  })
})
