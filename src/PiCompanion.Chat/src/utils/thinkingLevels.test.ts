import { afterEach, describe, expect, it } from 'vitest'
import { setLocale } from '@/i18n'
import { coerceThinkingLevel, thinkingLevelLabel, thinkingLevelOrder } from './thinkingLevels'

describe('thinkingLevelLabel', () => {
  afterEach(() => setLocale('zh-CN'))

  it('follows the interface language', () => {
    expect(thinkingLevelOrder.map(thinkingLevelLabel)).toEqual(['关闭', '最小', '低', '中', '高', '超高', '最大'])
    setLocale('en-US')
    expect(thinkingLevelOrder.map(thinkingLevelLabel)).toEqual(['None', 'Minimal', 'Low', 'Medium', 'High', 'Xhigh', 'Max'])
    expect(thinkingLevelLabel('custom')).toBe('custom')
  })
})

describe('coerceThinkingLevel', () => {
  it('keeps a supported level', () => {
    expect(coerceThinkingLevel('high', ['off', 'medium', 'high'])).toBe('high')
  })

  it('falls back to the closest lower supported level', () => {
    expect(coerceThinkingLevel('xhigh', ['off', 'low', 'high'])).toBe('high')
    expect(coerceThinkingLevel('high', ['off', 'medium'])).toBe('medium')
  })

  it('falls forward when no lower level is supported', () => {
    expect(coerceThinkingLevel('off', ['low', 'high'])).toBe('low')
  })

  it('uses off for a model without reasoning', () => {
    expect(coerceThinkingLevel('max', ['off'])).toBe('off')
  })

  it('returns null when the model exposes no recognized level', () => {
    expect(coerceThinkingLevel('high', [])).toBeNull()
  })
})
