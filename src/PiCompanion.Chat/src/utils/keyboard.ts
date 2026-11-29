export function isImeComposing(event: KeyboardEvent) {
  // Chromium reports keyCode 229 for the keydown that commits an IME candidate,
  // sometimes after isComposing has already flipped to false.
  return event.isComposing || event.keyCode === 229
}
