/** Starts every word with a capital, leaving the other letters as typed (so ABC stays ABC). */
export const capitalise = (text: string) =>
  text.replace(/(^|[\s\-(/&])(\p{Ll})/gu, (all, before: string, letter: string) => {
    const capital = letter.toUpperCase();
    return capital.length === letter.length ? before + capital : all;
  });

/** Capitalises names as they are typed, in every box marked data-capitalise. Returns a function that stops it. */
export function capitaliseWhileTyping() {
  const setValue = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")!.set!;
  const onInput = (e: Event) => {
    const box = e.target;
    if (!(box instanceof HTMLInputElement) || box.dataset.capitalise === undefined || (e as InputEvent).isComposing) return;
    const text = capitalise(box.value);
    if (text === box.value) return;
    const { selectionStart, selectionEnd } = box;
    // The browser's own setter, so React still sees the change; the cursor stays where it was.
    setValue.call(box, text);
    box.setSelectionRange(selectionStart, selectionEnd);
  };
  // On the window, so it runs before React reads the box.
  window.addEventListener("input", onInput, true);
  return () => window.removeEventListener("input", onInput, true);
}
