import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'
import { readGlobalStyles } from './test/readGlobalStyles'

const source = (relativePath: string) => readFileSync(
  fileURLToPath(new URL(relativePath, import.meta.url)),
  'utf8',
)

const tokens = source('./color-tokens.css')
const globalStyles = readGlobalStyles()
const implementation = [
  globalStyles,
  source('./components/ui/UiSelect.vue'),
  source('./components/ContextSessionPanel.vue'),
  source('./components/SettingsModal.vue'),
].join('\n')
const nativeTokens = source('../../PiCompanion.Desktop/Design/DesignTokens.xaml')
const nativeApp = source('../../PiCompanion.Desktop/App.xaml')
const tokenSource = source('../../../design/design-tokens.json')
const tokenGenerator = source('../../../scripts/generate-design-tokens.mjs')
const nativeThemeManager = source('../../PiCompanion.Desktop/Design/ThemeManager.cs')
const nativeMonitorCode = source('../../PiCompanion.Desktop/Monitor/MonitorWindow.xaml.cs')
const nativeImplementation = [
  source('../../PiCompanion.Desktop/MainWindow.xaml'),
  source('../../PiCompanion.Desktop/Monitor/MonitorWindow.xaml'),
  source('../../PiCompanion.Desktop/PromptComposer/PromptComposerWindow.xaml'),
].join('\n')

describe('color design tokens', () => {
  it('defines a consolidated palette and semantic application roles', () => {
    expect(tokens).toContain('--color-tone-1: #0b0b0b')
    expect(tokens).toContain('--color-tone-15: #ededed')
    expect(tokens).toContain('--color-bg-canvas: var(--color-tone-1)')
    expect(tokens).toContain('--color-text-primary: var(--color-tone-15)')
    expect(tokens).toContain('--color-success:')
    expect(tokens).toContain('--color-warning:')
    expect(tokens).toContain('--color-danger:')
    expect(tokens).toContain('--color-running: var(--color-info)')
    expect(tokens).toContain(':root[data-theme="light"]')
    expect(tokens).toContain('--color-tone-1: #f7f7f7')
    expect(tokens).toContain('--color-tone-15: #202020')
  })

  it('keeps implementation styles free of local color literals', () => {
    expect(implementation).not.toMatch(/#[\da-f]{3,8}\b/iu)
    expect(implementation).not.toMatch(/\brgba?\s*\(/iu)
    expect(implementation).not.toMatch(/\bhsla?\s*\(/iu)
  })

  it('loads color tokens before component styles', () => {
    const entry = source('./main.ts')
    expect(entry.indexOf("import './color-tokens.css'"))
      .toBeLessThan(entry.indexOf("import './styles.css'"))
  })

  it('keeps native windows aligned with the same tokenized palette', () => {
    expect(tokenSource).toContain('"$schemaVersion": 1')
    expect(tokenGenerator).toContain('GeneratedDesignTokens.cs')
    expect(nativeTokens).toContain('<Color x:Key="ColorNeutral1000">#0B0B0B</Color>')
    expect(nativeTokens).toContain('<Color x:Key="ColorNeutral100">#EDEDED</Color>')
    expect(nativeTokens).toContain('<SolidColorBrush x:Key="WindowBrush"')
    expect(nativeTokens).toContain('<Color x:Key="ColorRunning">#91A5B8</Color>')
    expect(nativeTokens).toContain('<SolidColorBrush x:Key="RunningBrush"')
    expect(nativeTokens).toContain('<SolidColorBrush x:Key="RunningSurfaceBrush"')
    expect(nativeTokens).toContain('Color="{DynamicResource ColorNeutral1000}"')
    expect(nativeApp).toContain('Value="{DynamicResource WindowBrush}"')
    expect(nativeImplementation).not.toMatch(/\{StaticResource [A-Za-z][A-Za-z0-9]*Brush\}/u)
    expect(nativeThemeManager).toContain('SetBrush("WindowBrush"')
    expect(nativeThemeManager).toContain('SetBrush("RunningBrush"')
    expect(nativeThemeManager).toContain('GeneratedDesignTokens.For(theme)')
    expect(nativeMonitorCode).toContain('RunStatus.WaitingForAnswer => "RunningBrush"')
    expect(nativeThemeManager).not.toContain('brush.Color = color')
    expect(nativeImplementation).not.toMatch(/#[\da-f]{3,8}\b/iu)
  })
})

type ThemeTokens = {
  tones: string[]
  status: { danger: { default: string } }
  effects: Record<string, string>
}
const parsedTokens = JSON.parse(tokenSource) as {
  semanticRoles: Record<string, string>
  themes: Record<'dark' | 'light', ThemeTokens>
}

function parseColor(value: string): [number, number, number, number] {
  const hex = /^#([\da-f]{6})$/iu.exec(value)
  if (hex) {
    const channel = (index: number) => Number.parseInt(hex[1]!.slice(index, index + 2), 16)
    return [channel(0), channel(2), channel(4), 1]
  }
  const rgb = /^rgb\((\d+) (\d+) (\d+)(?: \/ (\d+)%)?\)$/u.exec(value)
  if (!rgb) throw new Error(`Unsupported color ${value}`)
  return [Number(rgb[1]), Number(rgb[2]), Number(rgb[3]), rgb[4] ? Number(rgb[4]) / 100 : 1]
}

function composite(foreground: string, background: string) {
  const [r, g, b, alpha] = parseColor(foreground)
  const [br, bg, bb] = parseColor(background)
  const mix = (top: number, bottom: number) => Math.round(top * alpha + bottom * (1 - alpha))
  return `#${[mix(r, br), mix(g, bg), mix(b, bb)].map(channel => channel.toString(16).padStart(2, '0')).join('')}`
}

function luminance(value: string) {
  const [r, g, b] = parseColor(value).map(channel => {
    const srgb = channel / 255
    return srgb <= 0.03928 ? srgb / 12.92 : ((srgb + 0.055) / 1.055) ** 2.4
  })
  return 0.2126 * r! + 0.7152 * g! + 0.0722 * b!
}

function contrast(first: string, second: string) {
  const [lighter, darker] = [luminance(first), luminance(second)].sort((a, b) => b - a)
  return (lighter! + 0.05) / (darker! + 0.05)
}

function role(theme: ThemeTokens, name: string) {
  const tone = Number(parsedTokens.semanticRoles[name]!.replace('tone-', ''))
  return theme.tones[tone - 1]!
}

describe.each(['dark', 'light'] as const)('%s theme contrast', themeName => {
  const theme = parsedTokens.themes[themeName]
  const backgrounds = ['bgCanvas', 'bgSidebar', 'bgSurface', 'bgElevated']

  it.each(['textPrimary', 'textSecondary', 'textTertiary'])('keeps %s readable on every base surface', text => {
    for (const background of backgrounds) {
      expect(contrast(role(theme, text), role(theme, background)), `${text} on ${background}`)
        .toBeGreaterThanOrEqual(4.5)
    }
  })

  it('keeps the focus ring visible on every base surface', () => {
    for (const background of backgrounds) {
      expect(contrast(role(theme, 'focusRing'), role(theme, background)), `focusRing on ${background}`)
        .toBeGreaterThanOrEqual(3)
    }
  })

  it('keeps overlay foregrounds readable regardless of the content underneath', () => {
    for (const underlying of [theme.tones[0]!, theme.tones[15]!, '#ffffff', '#000000']) {
      const overlay = composite(theme.effects.overlaySolid!, underlying)
      expect(contrast(theme.effects.onOverlay!, overlay)).toBeGreaterThanOrEqual(4.5)
    }
  })

  it('keeps inverse text readable on solid danger buttons', () => {
    expect(contrast(role(theme, 'textInverse'), theme.status.danger.default)).toBeGreaterThanOrEqual(4.5)
  })
})

describe('contrast-sensitive usages', () => {
  it('uses the fixed overlay foreground and inverse danger button text', () => {
    expect(globalStyles).toContain('background: var(--color-overlay-solid); color: var(--color-on-overlay); }')
    expect(globalStyles).not.toMatch(/overlay-solid\); color: var\(--color-text-primary\)/u)
    expect(nativeImplementation).toMatch(/Content="启用完全访问"\s+Background="\{DynamicResource DangerBrush\}"\s+Foreground="\{DynamicResource TextInverseBrush\}"/u)
    expect(nativeTokens).toContain('<SolidColorBrush x:Key="FocusBrush" Color="{DynamicResource ColorNeutral350}" />')
    expect(nativeThemeManager).toContain('SetBrush("FocusBrush", palette.Tones[11]);')
  })

  it('converges WPF tokens, high contrast, theme sync, and motion durations (Stage 4 Batch A)', () => {
    const nativeMainCode = source('../../PiCompanion.Desktop/MainWindow.xaml.cs')
    const nativeColorTokens = source('../../PiCompanion.Desktop/Design/ColorDesignTokens.cs')
    const nativeMotionPrefs = source('../../PiCompanion.Desktop/Design/DesktopMotionPreferences.cs')
    const nativeMonitorAnimation = source('../../PiCompanion.Desktop/Monitor/MonitorWindow.StatusAnimation.cs')
    const nativeShell = source('../../PiCompanion.Desktop/Shell/DesktopShell.cs')

    // UI-406 WPF high contrast
    expect(nativeThemeManager).toContain('SystemParameters.HighContrast')
    expect(nativeThemeManager).toContain('SystemParameters.StaticPropertyChanged')
    expect(nativeThemeManager).toContain('SystemColors.WindowColor')
    expect(nativeThemeManager).toContain('SystemColors.HighlightColor')

    // UI-411 WPF Thickness, Duration, and shared templates
    expect(nativeTokens).toContain('<Thickness x:Key="SpacingThickness4">16</Thickness>')
    expect(nativeTokens).toContain('<Thickness x:Key="PaddingControl">12,8</Thickness>')
    expect(nativeTokens).toContain('<Duration x:Key="MotionDurationFast">0:0:0.12</Duration>')
    expect(nativeTokens).toContain('<Duration x:Key="MotionDurationSpin">0:0:0.75</Duration>')
    expect(nativeApp).toContain('x:Key="RoundedGrowingTextBox"')
    expect(nativeApp).toContain('x:Key="SkillSuggestionPopupBorderStyle"')
    expect(nativeApp).toContain('x:Key="SkillSuggestionListStyle"')
    expect(nativeApp).toContain('x:Key="ConfirmationOverlayBorderStyle"')
    expect(nativeApp).toContain('x:Key="ConfirmationCardBorderStyle"')

    // UI-412 WPF dynamic theme sync
    expect(nativeImplementation).not.toContain('Color="{StaticResource ColorShadow}"')
    expect(nativeThemeManager).toContain('SetShadowEffects(')
    expect(nativeMonitorCode).toContain('ResultPanel.SetResourceReference(Border.BorderBrushProperty, resourceKey)')
    expect(nativeMonitorCode).toContain('HeaderStatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, key)')
    expect(nativeMonitorCode).toContain('HeaderStatusHalo.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, key)')
    expect(nativeShell).toContain('_monitorWindow.RefreshTheme(theme)')
    expect(nativeShell).toContain('_trayIcon.RefreshTheme(theme)')
    expect(nativeMainCode).toContain('ColorDesignTokens.DwmBorderColorRef(_theme)')
    expect(nativeMainCode).not.toContain('0x00292929')
    expect(nativeColorTokens).toContain('IconSurface(AppTheme theme)')
    expect(nativeColorTokens).toContain('IconForeground(AppTheme theme)')

    // UI-413 WPF motion durations & global animation toggle
    expect(nativeMotionPrefs).toContain('SystemParameters.StaticPropertyChanged')
    expect(nativeMotionPrefs).toContain('nameof(SystemParameters.ClientAreaAnimation)')
    expect(nativeApp).toContain('Duration="{StaticResource MotionDurationFast}"')
    expect(nativeApp).toContain('DesktopMotionPreferences.Instance')
    expect(nativeMainCode).toContain('GeneratedDesignTokens.MotionSpin')
    expect(nativeMainCode).toContain('GeneratedDesignTokens.MotionFast')
    expect(nativeMonitorAnimation).toContain('GeneratedDesignTokens.MotionSpin')
    expect(nativeMonitorAnimation).toContain('GeneratedDesignTokens.MotionPulse')
    expect(nativeMonitorAnimation).not.toContain('TimeSpan.FromMilliseconds(900)')
    expect(nativeMonitorAnimation).not.toContain('TimeSpan.FromMilliseconds(440)')
    expect(nativeMonitorAnimation).not.toContain('TimeSpan.FromMilliseconds(360)')
  })
})
