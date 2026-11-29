import type { PiThinkingLevel } from '@/types/bridge'
import { localeCode } from '@/i18n'

export const thinkingLevelOrder: PiThinkingLevel[] = [
  'off',
  'minimal',
  'low',
  'medium',
  'high',
  'xhigh',
  'max',
]

const thinkingLevelLabels: Record<'zh-CN' | 'en-US', Record<string, string>> = {
  'zh-CN': {
    off: '关闭',
    minimal: '最小',
    low: '低',
    medium: '中',
    high: '高',
    xhigh: '超高',
    max: '最大',
  },
  'en-US': {
    off: 'None',
    minimal: 'Minimal',
    low: 'Low',
    medium: 'Medium',
    high: 'High',
    xhigh: 'Xhigh',
    max: 'Max',
  },
}

export function thinkingLevelLabel(value: string) {
  return thinkingLevelLabels[localeCode()][value] ?? value
}

export function coerceThinkingLevel(
  current: PiThinkingLevel,
  supported: readonly string[],
): PiThinkingLevel | null {
  const available = new Set(
    supported.filter((level): level is PiThinkingLevel => thinkingLevelOrder.includes(level as PiThinkingLevel)),
  )
  if (!available.size) return null
  if (available.has(current)) return current

  const currentIndex = thinkingLevelOrder.indexOf(current)
  for (let index = currentIndex; index >= 0; index -= 1) {
    const candidate = thinkingLevelOrder[index]!
    if (available.has(candidate)) return candidate
  }
  for (let index = currentIndex + 1; index < thinkingLevelOrder.length; index += 1) {
    const candidate = thinkingLevelOrder[index]!
    if (available.has(candidate)) return candidate
  }
  return null
}
