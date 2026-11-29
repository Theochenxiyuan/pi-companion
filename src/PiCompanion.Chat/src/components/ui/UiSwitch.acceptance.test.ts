import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import UiSwitch from './UiSwitch.vue'

describe('UiSwitch', () => {
  it('names the switch with its visible label and toggles from the label text', async () => {
    const wrapper = mount(UiSwitch, {
      attachTo: document.body,
      props: { modelValue: false },
      slots: { default: '启用定时任务' },
    })

    try {
      const control = wrapper.get('[role="switch"]')
      const label = wrapper.get('.ui-switch-label')
      expect(wrapper.element.tagName).toBe('LABEL')
      expect(control.attributes('aria-labelledby')).toBe(label.attributes('id'))
      expect(label.attributes('id')).toBeTruthy()

      await label.trigger('click')
      expect(wrapper.emitted('update:modelValue')).toEqual([[true]])
    } finally {
      wrapper.unmount()
    }
  })

  it('keeps an explicit aria-label and does not wrap an unlabeled switch in a label', () => {
    const wrapper = mount(UiSwitch, {
      props: { modelValue: true },
      attrs: { 'aria-label': '启用服务' },
    })

    expect(wrapper.element.tagName).toBe('SPAN')
    expect(wrapper.get('[role="switch"]').attributes('aria-label')).toBe('启用服务')
    expect(wrapper.get('[role="switch"]').attributes('aria-labelledby')).toBeUndefined()
  })
})
