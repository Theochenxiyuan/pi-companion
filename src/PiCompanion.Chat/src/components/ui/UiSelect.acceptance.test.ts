import { nextTick } from 'vue'
import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { UiDialog, UiSelect } from '@/components/ui'
import SkillsView from '@/components/SkillsView.vue'
import WorkspaceGitPanel from '@/components/WorkspaceGitPanel.vue'

describe('Stage 3 keyboard navigation and ARIA primitives', () => {
  it('supports arrow, Home, End, Enter, Escape, aria-controls, aria-activedescendant, and focus restoration in UiSelect', async () => {
    const wrapper = mount(UiSelect, {
      attachTo: document.body,
      props: {
        modelValue: 'medium',
        ariaLabelText: '推理等级',
        options: [
          { value: 'low', label: '低' },
          { value: 'medium', label: '中' },
          { value: 'high', label: '高' },
        ],
      },
    })

    const trigger = wrapper.get('.app-select-trigger')
    expect(trigger.attributes('aria-expanded')).toBe('false')
    expect(trigger.attributes('aria-controls')).toBeUndefined()

    ;(trigger.element as HTMLElement).focus()
    await trigger.trigger('keydown', { key: 'ArrowDown' })
    await nextTick()

    const listbox = document.body.querySelector<HTMLElement>('.app-select-menu[role="listbox"]')
    expect(listbox).not.toBeNull()
    expect(trigger.attributes('aria-expanded')).toBe('true')
    expect(trigger.attributes('aria-controls')).toBe(listbox?.id)
    expect(trigger.attributes('aria-activedescendant')).toBe(`${listbox?.id}-opt-1`)

    await trigger.trigger('keydown', { key: 'End' })
    await nextTick()
    expect(trigger.attributes('aria-activedescendant')).toBe(`${listbox?.id}-opt-2`)

    await trigger.trigger('keydown', { key: 'Home' })
    await nextTick()
    expect(trigger.attributes('aria-activedescendant')).toBe(`${listbox?.id}-opt-0`)

    await trigger.trigger('keydown', { key: 'Enter' })
    await nextTick()
    expect(wrapper.emitted('update:modelValue')).toEqual([['low']])
    expect(document.body.querySelector('.app-select-menu')).toBeNull()
    expect(document.activeElement).toBe(trigger.element)

    await trigger.trigger('keydown', { key: 'ArrowDown' })
    await nextTick()
    expect(document.body.querySelector('.app-select-menu')).not.toBeNull()
    await trigger.trigger('keydown', { key: 'Escape' })
    await nextTick()
    expect(document.body.querySelector('.app-select-menu')).toBeNull()
    expect(document.activeElement).toBe(trigger.element)

    wrapper.unmount()
  })

  it('supports keyboard filtering and Enter selection in searchable UiSelect', async () => {
    const wrapper = mount(UiSelect, {
      attachTo: document.body,
      props: {
        modelValue: 'openai/gpt-5',
        ariaLabelText: '模型',
        searchable: true,
        options: [
          { value: 'openai/gpt-5', label: 'GPT-5', group: 'OpenAI' },
          { value: 'anthropic/claude-4', label: 'Claude 4', group: 'Anthropic' },
          { value: 'google/gemini-3', label: 'Gemini 3', group: 'Google' },
        ],
      },
    })

    const trigger = wrapper.get('.app-select-trigger')
    await trigger.trigger('click')
    await nextTick()

    const searchInput = document.body.querySelector<HTMLInputElement>('.app-select-search')!
    expect(searchInput.getAttribute('role')).toBe('combobox')
    expect(searchInput.getAttribute('aria-controls')).toBeTruthy()

    searchInput.value = 'gem'
    searchInput.dispatchEvent(new Event('input'))
    await nextTick()
    searchInput.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }))
    await nextTick()

    expect(wrapper.emitted('update:modelValue')).toEqual([['google/gemini-3']])
    expect(document.activeElement).toBe(trigger.element)

    wrapper.unmount()
  })

  it('omits empty DialogDescription in UiDialog when no description prop is passed', () => {
    const withoutDescription = mount(UiDialog, {
      attachTo: document.body,
      props: { title: '编辑任务' },
      slots: { default: '<p>Body</p>' },
    })
    const contentWithout = document.body.querySelector('[role="dialog"]')!
    expect(contentWithout.querySelectorAll('.ui-visually-hidden')).toHaveLength(1)
    withoutDescription.unmount()

    const withDescription = mount(UiDialog, {
      attachTo: document.body,
      props: { title: '删除任务', description: '此操作不可撤销' },
      slots: { default: '<p>Body</p>' },
    })
    const contentWith = document.body.querySelector('[role="dialog"]')!
    expect(contentWith.querySelectorAll('.ui-visually-hidden')).toHaveLength(2)
    withDescription.unmount()
  })

  it('supports roving tabindex and arrow keys on SkillsView customization tabs', async () => {
    const wrapper = mount(SkillsView, {
      attachTo: document.body,
      props: {
        snapshot: null,
        loading: false,
        error: null,
        sidebarCollapsed: false,
      },
    })

    const tabs = wrapper.findAll('.customization-tab[role="tab"]')
    expect(tabs).toHaveLength(2)
    expect(tabs[0]!.attributes('tabindex')).toBe('0')
    expect(tabs[1]!.attributes('tabindex')).toBe('-1')
    expect(wrapper.get('[role="tabpanel"]').attributes('aria-labelledby')).toBe(tabs[0]!.attributes('id'))

    await tabs[0]!.trigger('keydown', { key: 'ArrowRight' })
    await nextTick()
    expect(tabs[0]!.attributes('tabindex')).toBe('-1')
    expect(tabs[1]!.attributes('tabindex')).toBe('0')
    expect(tabs[1]!.attributes('aria-selected')).toBe('true')
    expect(document.activeElement).toBe(tabs[1]!.element)

    wrapper.unmount()
  })

  it('closes the Git branch menu on Escape from search input and restores focus to the trigger', async () => {
    const wrapper = mount(WorkspaceGitPanel, {
      attachTo: document.body,
      props: {
        workingDirectory: 'D:\\work',
        update: {
          requestId: 'git-1',
          workingDirectory: 'D:\\work',
          repositoryRoot: 'D:\\work',
          isRepository: true,
          branch: 'main',
          isDetached: false,
          canManageBranches: true,
          operationState: 'None',
          branches: [
            { name: 'main', shortHash: 'abc1234', subject: 'init', isCurrent: true },
            { name: 'feature/a11y', shortHash: 'def5678', subject: 'a11y', isCurrent: false },
          ],
          entries: [],
          error: null,
        },
        historyUpdate: null,
        actionResult: null,
        pendingAction: null,
      },
    })

    const trigger = wrapper.get('.git-current-branch')
    await trigger.trigger('click')
    await nextTick()

    const search = wrapper.get('.git-branch-search input')
    expect(search.attributes('aria-label')).toBe('搜索分支')
    ;(search.element as HTMLElement).focus()
    await search.trigger('keydown', { key: 'ArrowDown' })
    await search.trigger('keydown', { key: 'Escape' })
    await nextTick()

    expect(wrapper.find('.git-branch-menu').exists()).toBe(false)
    expect(document.activeElement).toBe(trigger.element)

    const gitTabs = wrapper.findAll('.git-mode-tabs [role="tab"]')
    expect(gitTabs).toHaveLength(3)
    expect(gitTabs[0]!.attributes('tabindex')).toBe('0')
    expect(gitTabs[1]!.attributes('tabindex')).toBe('-1')
    await gitTabs[0]!.trigger('keydown', { key: 'ArrowRight' })
    await nextTick()
    expect(gitTabs[1]!.attributes('aria-selected')).toBe('true')
    expect(document.activeElement).toBe(gitTabs[1]!.element)

    wrapper.unmount()
  })
})
