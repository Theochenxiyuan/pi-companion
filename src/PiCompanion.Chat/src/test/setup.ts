import { config, enableAutoUnmount } from '@vue/test-utils'
import { afterEach } from 'vitest'

enableAutoUnmount(afterEach)

class ResizeObserverMock implements ResizeObserver {
  disconnect() {}
  observe() {}
  unobserve() {}
}

globalThis.ResizeObserver ??= ResizeObserverMock
globalThis.requestAnimationFrame ??= (callback: FrameRequestCallback) =>
  window.setTimeout(() => callback(performance.now()), 0)
globalThis.cancelAnimationFrame ??= (handle: number) => window.clearTimeout(handle)

config.global.stubs = {
  ...config.global.stubs,
  DialogPortal: {
    template: '<slot />',
  },
  UiButton: false,
  UiDialog: false,
  UiFloatingMenu: false,
  UiInput: false,
  UiListbox: false,
  UiMenu: false,
  UiMenuItem: false,
  UiMenuRadioItem: false,
  UiNativeSelect: false,
  UiSelect: false,
  UiSwitch: false,
  UiTextarea: false,
}
